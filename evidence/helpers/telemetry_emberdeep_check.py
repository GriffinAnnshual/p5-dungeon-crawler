"""Correlate one real Emberdeep SAVE_FAILED request through API logs and Grafana.

Run from the P5 repository root with W5_PACKAGE set:
    python -B evidence/helpers/telemetry_emberdeep_check.py --workspace runs/telemetry-emberdeep
"""
import argparse
import importlib.util
import json
import os
import subprocess
import sys
import time


def load_runner(package):
    sys.path.insert(0, package)
    spec = importlib.util.spec_from_file_location("integrated_release_run", os.path.join(package, "run.py"))
    if spec is None or spec.loader is None:
        raise RuntimeError(f"Could not load the integrated-release runner from {package}")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def read_json_lines(path):
    with open(path, encoding="utf-8") as file:
        return [json.loads(line) for line in file if line.strip()]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--workspace", required=True, help="new evidence folder; must not already contain files")
    parser.add_argument("--source", default="source", help="P5 API source folder (default: source)")
    args = parser.parse_args()

    package = os.environ.get("W5_PACKAGE")
    if not package or not os.path.isfile(os.path.join(package, "run.py")):
        parser.error("Set W5_PACKAGE to the integrated-release folder containing run.py")

    runner = load_runner(package)
    workspace = runner.w.new_workspace(args.workspace)
    source = os.path.abspath(args.source)
    spans_path = os.path.join(workspace, "action-spans.jsonl")
    result_path = os.path.join(workspace, "result.json")
    processes = runner.w.Processes()
    obs = None

    try:
        if not runner.podman_ok():
            runner.w.fail("Podman is unavailable; real Loki/Grafana evidence cannot be collected.")
        obs = runner.start_observability(workspace, processes)
        if obs is None:
            runner.w.fail("Loki/Grafana did not start; no Grafana evidence was collected.")

        collector_port = runner.w.free_port()
        collector_command = [
            sys.executable,
            os.path.join(package, "collector", "collector.py"),
            "--port", str(collector_port),
            "--out", spans_path,
            "--loki", obs["loki"],
        ]
        collector = processes.start(
            "collector",
            collector_command,
            cwd=workspace,
            env=dict(os.environ),
            log_path=os.path.join(workspace, "collector.log"),
        )
        if not runner.w.wait_ready(f"http://127.0.0.1:{collector_port}/healthz", 20, collector):
            runner.w.fail("Collector bridge did not start; see collector.log.")

        stack_args = argparse.Namespace(source=source, hint_mode="success", port=None)
        stack = runner.Stack(
            stack_args,
            workspace,
            processes,
            port=runner.w.free_port(),
            extra_env={"COLLECTOR_URL": f"http://127.0.0.1:{collector_port}/v1/action-spans"},
        )
        stack.prepare()
        stack.start_hint()
        stack.start_api()

        status, _, created = runner.w.http(
            "POST", stack.base + "/api/sessions", {"boardId": "emberdeep", "seed": 2}
        )
        if status != 201:
            runner.w.fail(f"Emberdeep session creation returned HTTP {status}: {created}")
        session_id = created["sessionId"]

        status, _, accepted = runner.w.http(
            "POST",
            f"{stack.base}/api/sessions/{session_id}/actions",
            {"type": "wait"},
        )
        if status != 200:
            runner.w.fail(f"Accepted Emberdeep action returned HTTP {status}: {accepted}")
        _, _, confirmed = runner.w.http("GET", f"{stack.base}/api/sessions/{session_id}")

        failure_status, _, failure = runner.w.http(
            "POST",
            f"{stack.base}/api/sessions/{session_id}/actions",
            {"type": "wait"},
            headers={"X-Training-Failure": "after-write"},
        )
        request_id = failure.get("requestId") if isinstance(failure, dict) else None
        _, _, after = runner.w.http("GET", f"{stack.base}/api/sessions/{session_id}")
        if not request_id:
            runner.w.fail(f"Failed Emberdeep response did not contain a requestId: {failure}")

        query = None
        for _ in range(30):
            query = runner.grafana_query(obs, request_id)
            if any(record.get("requestId") == request_id for record in query["records"]):
                break
            time.sleep(1)

        log_records = read_json_lines(os.path.join(workspace, "api.log"))
        span_records = read_json_lines(spans_path)
        log_match = any(request_id in record.get("Message", "") for record in log_records)
        api_action_logs = [
            record for record in log_records
            if request_id in record.get("Message", "") and "completed" in record.get("Message", "")
        ]
        spans = [record for record in span_records if record.get("requestId") == request_id]
        grafana_records = [record for record in query["records"] if record.get("requestId") == request_id]
        api_trace_ids = [record.get("State", {}).get("TraceId") for record in api_action_logs]
        span_trace_ids = [record.get("traceId") for record in spans]
        grafana_trace_ids = [record.get("traceId") for record in grafana_records]
        trace_id = failure.get("traceId") or (api_trace_ids[0] if api_trace_ids else None)
        unchanged = confirmed == after
        checks = {
            "response is 500 SAVE_FAILED with requestId": failure_status == 500
            and failure.get("code") == "SAVE_FAILED" and failure.get("requestId") == request_id,
            "GET after failure equals the confirmed stored state": unchanged,
            "api.log contains this requestId": log_match,
            "action span contains this requestId and rejection status": any(
                record.get("status") == 500 and record.get("outcome") == "rejected" for record in spans
            ),
            "Grafana data source contains this requestId and rejection status": any(
                record.get("status") == 500 and record.get("outcome") == "rejected" for record in grafana_records
            ),
            "API log, action span and Grafana record share a traceId": bool(trace_id)
            and trace_id in api_trace_ids and trace_id in span_trace_ids and trace_id in grafana_trace_ids,
        }
        for name, passed in checks.items():
            runner.w.say(f"  {'ok  ' if passed else 'FAIL'} {name}")

        runner.w.write_json(os.path.join(workspace, "grafana-query.json"), query)
        runner.w.write_json(result_path, {
            "sessionId": session_id,
            "requestId": request_id,
            "traceId": trace_id,
            "responseStatus": failure_status,
            "response": failure,
            "confirmedState": confirmed,
            "stateAfterFailure": after,
            "storedStateUnchanged": unchanged,
            "apiLogMatched": log_match,
            "actionSpans": spans,
            "grafanaRecords": grafana_records,
            "checks": checks,
        })
        runner.w.say(f"Emberdeep failed action: HTTP {failure_status} {failure.get('code')} requestId {request_id}")
        runner.w.say(f"Evidence: {workspace}\\api.log, {spans_path}, {workspace}\\grafana-query.json, {result_path}")
        runner.w.say("PASS Emberdeep telemetry correlation" if all(checks.values()) else "FAIL Emberdeep telemetry correlation")
        return 0 if all(checks.values()) else 1
    finally:
        processes.stop()
        if obs:
            subprocess.run(["podman", "pod", "rm", "-f", obs["pod"]], capture_output=True)
            runner.w.say(f"removed own observability pod {obs['pod']}")


if __name__ == "__main__":
    sys.exit(main())

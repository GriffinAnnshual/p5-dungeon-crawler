"""Restart evidence helper (acceptance item 3).

    python restart_check.py before <base> <golden.json> <out.json>   play to floor 2, inject SAVE_FAILED, record GET
    python restart_check.py after  <base> <out.json>                 GET the same ID after the restart and compare
"""
import json
import sys
import urllib.error
import urllib.request


def call(method, url, body=None, headers=None):
    data = None if body is None else json.dumps(body).encode()
    req = urllib.request.Request(url, data=data, method=method,
                                 headers={"Content-Type": "application/json", **(headers or {})})
    try:
        with urllib.request.urlopen(req, timeout=20) as r:
            return r.status, json.loads(r.read() or b"null")
    except urllib.error.HTTPError as e:
        return e.code, json.loads(e.read() or b"null")


def before(base, golden_path, out):
    golden = json.load(open(golden_path, encoding="utf-8"))
    status, run = call("POST", f"{base}/api/sessions", {"boardId": "emberdeep", "seed": golden["seed"]})
    assert status == 201, status
    sid = run["sessionId"]
    played = 0
    for action in golden["actions"]:
        status, run = call("POST", f"{base}/api/sessions/{sid}/actions", action)
        assert status == 200, (status, run)
        played += 1
        if run["view"]["floor"] == 2 and played % 5 == 0:
            break
    status, failed = call("POST", f"{base}/api/sessions/{sid}/actions", {"type": "wait"}, {"X-Training-Failure": "after-write"})
    status_get, stored = call("GET", f"{base}/api/sessions/{sid}")
    record = {"sessionId": sid, "actionsPlayed": played, "saveFailedStatus": status, "saveFailedBody": failed,
              "getAfterFailureEqualsLastAccepted": stored == run, "storedBeforeRestart": stored}
    json.dump(record, open(out, "w", encoding="utf-8"), indent=2)
    v = stored["view"]
    print(f"session {sid}: {played} actions, floor {v['floor']}, turn {v['turn']}, hp {v['player']['hp']}, score {v['score']}")
    print(f"injected failure: {status} {failed['code']} request {failed['requestId']}; GET unchanged: {stored == run}")


def after(base, out):
    record = json.load(open(out, encoding="utf-8"))
    status, stored = call("GET", f"{base}/api/sessions/{record['sessionId']}")
    same = status == 200 and stored == record["storedBeforeRestart"]
    record["getAfterRestartStatus"] = status
    record["getAfterRestartEqualsBefore"] = same
    json.dump(record, open(out, "w", encoding="utf-8"), indent=2)
    print(f"after restart: GET {record['sessionId']} -> {status}; identical to before the restart: {same}")
    return 0 if same else 1


if __name__ == "__main__":
    if sys.argv[1] == "before":
        before(*sys.argv[2:5])
    else:
        sys.exit(after(*sys.argv[2:4]))

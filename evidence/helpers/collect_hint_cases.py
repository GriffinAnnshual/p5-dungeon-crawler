"""Collect the three hint usefulness cases (start, beside a monster, low HP) from a running server.

    python collect_hint_cases.py <base> <golden.json> <out.json>

Replays the golden route in a new session, asks for a hint at turns 0, 16 and 38, and checks that the GET
after each hint equals the GET before it (advice is never applied).
"""
import json
import sys
import urllib.error
import urllib.request

CASES = {"start": 0, "monster": 16, "lowhp": 38}
STEP = {"north": (0, -1), "east": (1, 0), "south": (0, 1), "west": (-1, 0)}


def call(method, url, body=None):
    data = None if body is None else json.dumps(body).encode()
    req = urllib.request.Request(url, data=data, method=method, headers={"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(req, timeout=20) as r:
            return r.status, json.loads(r.read() or b"null")
    except urllib.error.HTTPError as e:
        return e.code, json.loads(e.read() or b"null")


def label(a):
    return f"move {a['direction']}" if a["type"] == "move" else a["type"]


def describe(base, sid, envelope):
    v = envelope["view"]
    me = v["player"]
    adjacent = [f"{m['kind']} ({m['hp']} HP)" for m in v["monsters"]
                if (m["pos"]["x"] - me["pos"]["x"], m["pos"]["y"] - me["pos"]["y"]) in STEP.values()]
    status, hint = call("POST", f"{base}/api/sessions/{sid}/hint", {})
    assert status == 200, (status, hint)
    _, after = call("GET", f"{base}/api/sessions/{sid}")
    return {
        "turn": v["turn"], "floor": v["floor"], "hp": f"{me['hp']}/{me['maxHp']}", "potions": me["potions"],
        "adjacent": adjacent, "seen_stairs": any(">" in row for row in v["rows"]),
        "seen_items": [i["kind"] for i in v["items"]],
        "unexplored_tiles": sum(row.count(" ") for row in v["rows"]),
        "permitted": [label(a) for a in envelope["permitted"]],
        "hint": hint["hint"], "source": hint["source"], "requestId": hint["requestId"],
        "unchanged": after == envelope,
    }


def main(base, golden_path, out):
    golden = json.load(open(golden_path, encoding="utf-8"))
    status, run = call("POST", f"{base}/api/sessions", {"boardId": "emberdeep", "seed": golden["seed"]})
    assert status == 201, (status, run)
    sid = run["sessionId"]
    cases = {}
    for turn, action in enumerate([None] + golden["actions"]):
        if action is not None:
            status, run = call("POST", f"{base}/api/sessions/{sid}/actions", action)
            assert status == 200, (status, run)
        for name, at in CASES.items():
            if turn == at:
                cases[name] = describe(base, sid, run)
        if len(cases) == len(CASES):
            break
    json.dump({"sessionId": sid, "cases": cases}, open(out, "w", encoding="utf-8"), indent=2)
    for name, c in cases.items():
        print(f"{name}: turn {c['turn']} {c['hp']} adjacent={c['adjacent']} items={c['seen_items']} -> "
              f"{c['hint']['explanation']} [{c['source']} {c['requestId']} unchanged={c['unchanged']}]")


if __name__ == "__main__":
    main(*sys.argv[1:4])

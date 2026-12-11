# Handover: Emberdeep on the academy game service (P5)

Emberdeep is a three-floor dungeon crawler. It is added as a second board (`emberdeep`) on the Week 5 integrated
release, beside the unchanged 3×3 treasure hunt (`reference`). Branch `main` (merged from `p5/emberdeep`). Final release:
`localhost/academy-w5-api:known-good-5c241f0862aa` at configuration `7bc8851` (see section 6).

**Install first:** .NET 10 SDK, Python 3.12+, Node 22+, Git, and (for sections 6 and 9) Podman with its machine
running (`podman machine start`).

Setup used by every command below. Open PowerShell **in the `p5-dungeon-crawler` folder** (the repository root)
and set these once per window:

```powershell
$package = Resolve-Path "..\SharePoint-Drive\Week 5\Assests\integrated-release" -ErrorAction SilentlyContinue
if ($package) { $env:W5_PACKAGE = $package.Path }
else { $env:W5_PACKAGE = Read-Host "Full path to integrated-release (the folder containing run.py)" }
if (-not (Test-Path "$env:W5_PACKAGE\run.py")) { throw "W5_PACKAGE must point to the folder containing run.py" }
$pythonCommand = Get-Command python.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $pythonCommand) { throw "Install Python 3.12 or newer, then reopen PowerShell" }
$py = $pythonCommand.Source
if ($py.Contains('\WindowsApps\')) { throw "python.exe points to the Microsoft Store alias; install desktop Python 3.12+ and reopen PowerShell" }
$pythonVersion = & $py --version
if ($LASTEXITCODE -ne 0 -or [version]($pythonVersion -replace "^Python\s+", "") -lt [version]"3.12") {
  throw "Python 3.12 or newer is required; found $pythonVersion"
}
Write-Output "Using $py ($pythonVersion)"
$env:W5_BROWSER_DIR = "$env:W5_PACKAGE\browser"
Push-Location $env:W5_BROWSER_DIR; npm ci; Pop-Location                                    # once: installs the course's pinned Playwright
```

## 1. Purpose and controls

- **Purpose.** A really playable game on the course's service: seeded floors, fog of war, monsters that act
  after every turn, potions, levels, a boss (the Ember Warden) and an exit that opens only after the boss is down.
- **The server decides everything.** The browser sends one action and draws only what the API confirms. The
  rules are pure C# (`source/Rules/Dungeon/`), so the same seed and actions always give the same run.
- **The browser sees only what the player can see.** Responses carry a view (seen tiles, visible monsters, seen
  items), never the full state. Unseen tiles are sent as spaces.
- **Refused actions change nothing.** Every rejection returns the error contract (`code`, `message`,
  `requestId`), and a following GET equals the last accepted state.
- **Hints are advice only.** They are computed from the stored run, gated against the rules' permitted actions,
  and never applied.
- **Sound is optional.** Original, quiet effects are synthesized in the browser, are off by default, and start
  only after the player enables them.
- **Storage is never deleted to reset.** "New run" creates a new session; old sessions stay stored.

## 2. Architecture

```
browser /play/ (wwwroot/play: index.html, game.js, render.js, api.js, sound.js, play.css)
   |  POST /api/sessions {"boardId":"emberdeep","seed":2}      GET /api/sessions/{id}
   |  POST /api/sessions/{id}/actions {"type":"move","direction":"east"}     POST /api/sessions/{id}/hint
   v
ASP.NET Core API (Routes.cs: dungeon store checked first, then the supplied treasure-hunt path)
   |-- Academy.Rules.Dungeon: DungeonRules.Apply / PermittedActions / View   (pure C#, seeded xorshift32)
   |-- SqliteDungeonStore -> existing Sessions table (BoardId = "emberdeep"), GAME_DB, retained /data
   \-- HintClient.AskDungeonAsync -> hint server POST /api/hint/dungeon (view + permitted only)
                                        \-- dungeon-advisor.mjs: simulated model + gate + fallback
```

No new table and no new migration: Emberdeep rows use the existing `Sessions` table and are told apart by
`BoardId`.

## 3. API examples

Create a run (the seed is optional, any 32-bit integer):

```
POST /api/sessions   {"boardId":"emberdeep","seed":2}
-> 201, Location: /api/sessions/{id}
   {"sessionId":"…","boardId":"emberdeep","id":"…","view":{…},"permitted":[…]}
```

A stored run (real GET from the restart evidence, shortened; `rows` and `visible` cut):

```json
{"sessionId":"c0dbe54315974e84b5f7115ea535d944","boardId":"emberdeep","id":"c0dbe54315974e84b5f7115ea535d944",
 "view":{"floor":2,"width":21,"height":15,
   "player":{"pos":{"x":5,"y":10},"hp":16,"maxHp":25,"attack":4,"defence":1,"level":2,"xp":14,"potions":0,"hasBlade":false},
   "monsters":[{"id":"m2-5","kind":"goblin","pos":{"x":5,"y":11},"hp":7,"maxHp":7,"attack":3,"defence":1,"xp":5}, "…"],
   "items":[{"id":"i2-1","kind":"gold","pos":{"x":4,"y":12},"amount":6}, "…"],
   "gold":25,"kills":4,"score":65,"turn":85,"bossDefeated":false,"status":"playing",
   "log":["…","You descend to floor 2."]},
 "permitted":[{"type":"move","direction":"north","item":null}, "…", {"type":"wait","direction":null,"item":null}]}
```

Actions: `{"type":"move","direction":"north|east|south|west"}` (walking into a monster attacks it),
`{"type":"wait"}`, `{"type":"use","item":"potion"}`, `{"type":"descend"}`.

| Request | Response |
|---|---|
| Legal action | 200, the new envelope |
| Malformed JSON, unknown type, direction or item | 400 `INVALID_REQUEST` |
| Wall, edge, no potion, full health, not on the stairs | 409 `ILLEGAL_ACTION`, message `Action rejected (WALL); confirmed state is unchanged.` (the code in brackets names the rule) |
| Any action after the run is won or lost | 409 `GAME_COMPLETE` |
| Save failure (`X-Training-Failure: after-write`, only with `TRAINING_FAILURES=1`) | 500 `SAVE_FAILED`, e.g. `{"code":"SAVE_FAILED","message":"The session could not be saved; confirmed state is unchanged.","requestId":"req-e56439f28dfe"}` |
| Unknown session | 404 |

Hint (real, from `hint-cases.json`): `POST /api/sessions/{id}/hint {}` returns
`{"hint":{"action":{"type":"move","direction":"west"},"explanation":"Simulated model: attack the rat to the west (4 HP left)."},"source":"model","requestId":"req-af58431e86bd"}`.
A finished run gets `"hint": null`; if the hint server is down the API answers 503 `HINT_UNAVAILABLE` and the
game stays playable.

## 4. Startup and tests

| Purpose | Command | Expected |
|---|---|---|
| Play locally | `& $py -B "$env:W5_PACKAGE\run.py" serve --source source --workspace runs\retained --hint-mode success`, then open `http://127.0.0.1:5055/play/` | `Serving.`; exit 0 on Ctrl+C |
| HTTP checks | `& $py -B "$env:W5_PACKAGE\run.py" test --source source --workspace runs\<new>` | `PASS run.py test`, exit 0 |
| Rehearsal (3 modes) | `… run.py rehearse --source source --workspace runs\<new> --hint-mode success` (and `validation`, `timeout`) | `PASS rehearsal`, exit 0 |
| Rules | `dotnet test source\Rules.Tests` | 3554 passed (3464 on 5 Dec, plus 90 purity cases added 11 Dec) |
| Hint advisor | `node --test source\hint-server\` | 16 passed |
| Browser | `node browser-tests\completed-run.mjs http://127.0.0.1:5055` (also `reload-continue.mjs`, `keyboard-access.mjs`, `sound-effects.mjs`) | `PASS …`, exit 0 |
| Emberdeep telemetry correlation | `& $py -B evidence\helpers\telemetry_emberdeep_check.py --workspace runs\telemetry-emberdeep` | `PASS Emberdeep telemetry correlation`; the same request ID appears in `api.log`, `action-spans.jsonl` and the Grafana data source; GET is unchanged |

`test` and `rehearse` need a **new** workspace folder each time, for example `runs\replay-test-1`, then
`runs\replay-test-2`. `serve` may reuse one. `serve` keeps the window busy until Ctrl+C, so run the browser
tests in a **second** PowerShell window (with the same setup lines). Last full run:
[`full-run/exit-codes.txt`](full-run/exit-codes.txt) (all 0).

## 5. Simulated hint modes

| Mode | What the simulated model does | What the player gets |
|---|---|---|
| `success` | Drinks at half health or below, attacks an adjacent monster, then heads for the exit (boss down), the nearest monster, the nearest item, unexplored areas, and only then the stairs | `source: model` |
| `validation` | Answers "move up", which is never permitted | The gate rejects it; `source: fallback`, the first safe permitted action |
| `timeout` | Answers after 4× the deadline | The deadline wins; `source: fallback` |

Fallback order: potion at 30% health or below, else the first move (N, E, S, W), else descend, else wait.
Limits: no live provider and no keys. A hint is legal by construction, but helpfulness is a human judgement
([`hint-judgements.md`](hint-judgements.md)). The released deployment runs hints in `timeout` mode, so it always shows
the fallback.

## 6. Identities

| What | Value |
|---|---|
| Branch / last code commit | `main` / `172cde048b84bd32f1a81700b4853381ad94df74` (sound effects and Emberdeep trace evidence) |
| Release source commit | `5c241f0862aaedc64b76be8b5e20ce308c876461` (in `runs/release/source`) |
| Image tag and ID | `localhost/academy-w5-api:known-good-5c241f0862aa`, `2c4d780548e421b9dba3d5cec1f84b2947b75427ee04bd09bfd1aad6d39938c8` |
| Configuration commit | `7bc88512a62ff62a6247f70871740f08485e1ef1` |
| Runtime image ID (after the last sync) | `2c4d780548e4…`, the same as the image |
| Known-good (restore target) | `localhost/academy-w5-api:known-good-3d9f3c06caa2`, `4beeadf5402f…` |

Every passing image is tagged `known-good-<commit>` by `release.py`; the tag alone does not mean "restore
target". Full record: [`release/release-record.md`](release/release-record.md).

## 7. Retained directory and reset

- Local: `runs\retained\data\game.db`. Released: Podman volume `academy-w5-rel-8c3ce166-data`, mounted at `/data`.
- Restarting `serve` on the same workspace, or re-syncing, keeps every session: the run continues with the same
  ID and every field ([`restart/`](restart/)).
- To start again, press **New run** (or `POST /api/sessions`). This creates a new session and the old run stays
  stored. **Never delete the database or the volume to reset.**
- The browser remembers the current run in `localStorage` (`emberdeep.sessionId`). `/play/?seed=N` starts a
  seeded run, then drops `?seed` from the address so a reload continues it.

## 8. Migration assumptions

- Migrations are applied explicitly (`Api.dll --migrate`, the release's init container). Only
  `20261010222958_InitialSessions` exists; P5 added none. A second run prints `No pending migrations`.
- Restoring an older image does **not** roll back data. Both images read the same table, which is why the restore
  in section 9 worked with the database kept. An older image has no Emberdeep page: `/play/` returns 404, and
  Emberdeep rows stay stored until the candidate is selected again.
- The first `select` pins the migration image (`…known-good-cfe4ccd7dfd7`). Later selections change only the app
  image.

## 9. Restore commands

**Where this works.** `runs\` is not in git, so the release workspace, its passing pipeline records, the images
and the Podman volume exist **only on the author's laptop**. On another machine, `select` fails with "has no
passing pipeline result in this workspace". To practise the restore there, build a fresh release workspace
first: `release.py init --workspace runs\release2` (a new folder), copy in this repository's `source\` and
commit it in `runs\release2\source`, run `pipeline`, then use `select` / `sync` with the image tags it prints.
On the author's laptop the commands below work as written.

```powershell
& $py -B "$env:W5_PACKAGE\release.py" select --workspace runs\release --image localhost/academy-w5-api:known-good-3d9f3c06caa2
& $py -B "$env:W5_PACKAGE\release.py" sync   --workspace runs\release      # runs check; expect PASS functional check
# back to the release:
& $py -B "$env:W5_PACKAGE\release.py" select --workspace runs\release --image localhost/academy-w5-api:known-good-5c241f0862aa
& $py -B "$env:W5_PACKAGE\release.py" sync   --workspace runs\release
```

`release.py stop --workspace runs\release` stops the local pod and keeps the volume.

## 10. Request-ID diagnosis

1. The page shows a refused action as `CODE: message (request req-…)`.
2. Find **the ID from your own error box** in the API log, which `serve` writes into its workspace:
   `Select-String req-xxxxxxxxxxxx runs\retained\api.log` (the recorded example is `req-e56439f28dfe`). You see the warning
   (`Save failed for req-…`) and the action line (`… completed 500 rejected <traceId>`).
3. Grafana (`run.py telemetry`): open the dashboard "Hint request evidence" and type the request ID. The
   data-source check filters by that ID ([`telemetry/`](telemetry/)).
4. Then GET the session. After any refused action it equals the last accepted state.

## 11. Limitations and follow-up owners

| Limitation | Owner |
|---|---|
| Release ran as LOCAL RECONCILE in Podman, not through Argo CD | learner-01: local kind cluster created; Argo CD paused after image certificate failure, pending facilitator/IT guidance. See [`local-kubernetes.md`](local-kubernetes.md). Trainer confirmation of the Podman route is still needed. |
| Only if a classroom release is ever done: its prebuilt hint image lacks `dungeon-advisor.mjs`; rebuild it from `hint-server/Containerfile` | Facilitator |
| Simulated hint model only; helpfulness judged by a person | learner-01 (judgements recorded 11 Dec in `hint-judgements.md`) |
| Peer replay done on 11 Dec 2026 by Rushwanth Balaji; nothing was reported as unclear, and the restore was read but not executed ([`peer-replay.md`](peer-replay.md)) | — |
| Minor issues deferred from review (wall bump shown as an error box, the log re-read by screen readers, no confirm on New run, no `actionType` span tag, sight not always symmetric) | learner-01; see [`review-record.md`](review-record.md) |

## Reviewer quick reference

### The trace at a glance

| Link in the chain | Value | Where to see it |
|---|---|---|
| Source commit released | `5c241f0862aaedc64b76be8b5e20ce308c876461` | [`release/release-source-history.txt`](release/release-source-history.txt) |
| Image tag | `localhost/academy-w5-api:known-good-5c241f0862aa` | [`release/21-pipeline-sound-effects-result.json`](release/21-pipeline-sound-effects-result.json) |
| Image ID (SHA-256) | `sha256:2c4d780548e421b9dba3d5cec1f84b2947b75427ee04bd09bfd1aad6d39938c8` | same result; runtime image ID in [`release/27-final-sound-effects-check.json`](release/27-final-sound-effects-check.json) is identical |
| Configuration revision bump | `fe32eff` → `7bc8851`: restore to known-good, then reselect the sound-effects image | [`release/configuration-history.txt`](release/configuration-history.txt) (all selections, with diffs) |
| Failed action's request ID → .NET log | `req-e56439f28dfe` (Emberdeep, 500 `SAVE_FAILED`) → `Save failed for req-e56439f28dfe` and `Game action req-e56439f28dfe completed 500 rejected <traceId>` | [`restart/emberdeep-save-failed-api-log.txt`](restart/emberdeep-save-failed-api-log.txt) |
| Emberdeep request ID → API log, span and Grafana | `req-825fc5642904` / shared trace ID; failed save, and GET unchanged | [`telemetry/emberdeep-api.log`](telemetry/emberdeep-api.log), [`telemetry/emberdeep-action-spans.jsonl`](telemetry/emberdeep-action-spans.jsonl), [`telemetry/emberdeep-grafana-query.json`](telemetry/emberdeep-grafana-query.json), [`telemetry/emberdeep-result.json`](telemetry/emberdeep-result.json) |
| Earlier supplied-flow request ID → Grafana data source | `req-633bd18fa8f2` → `PASS request-filtered data-source check` | [`telemetry/run-telemetry-output.txt`](telemetry/run-telemetry-output.txt), [`telemetry/grafana-query.json`](telemetry/grafana-query.json) |
| Failure caught by the release check | `req-410961ac8094` (503 `HINT_UNAVAILABLE`; the hint container exited with `ERR_MODULE_NOT_FOUND`) | [`release/05-sync-candidate-cfe4ccd-FAIL-hint-image.log`](release/05-sync-candidate-cfe4ccd-FAIL-hint-image.log) |

`run.py telemetry` injects its failure into the supplied treasure-hunt flow. So the Grafana correlation uses that
request ID, and the Emberdeep failure is correlated through the .NET log. Both go through the same middleware and
log pipeline.

### Rules purity and regression tests

The rules never change the state they are given. `Rules.Tests/Dungeon/PurityTests.cs` applies every action
(legal, illegal and malformed) to 90 played states and checks that the input is byte-for-byte unchanged. It was
shown to fail when `Apply` was temporarily made to edit the monster list in place.

| Regression test | The bug it prevents |
|---|---|
| `ProgressionTests.Drinking_at_full_hp_is_rejected_FULL_HP_and_keeps_the_potion`, and the HTTP check "drinking at full health returns 409" | Wasting a potion at full health (accepted before the review) |
| `ViewTests.Every_accepted_action_is_permitted` | The rules accepting an action the page never offers (how the FULL_HP bug hid) |
| `hint-server/containerfile.test.mjs` | A hint module missing from the image, so released hints return 503 (found by the first release check) |
| `browser-tests/keyboard-access.mjs` | Space or Enter on a focused button being taken as Wait / Take-the-stairs |
| `hint-server/dungeon-advisor.test.mjs`, "explores unseen rooms before taking known stairs" | Hints rushing the stairs and leaving the player under-levelled for the Warden |
| `PurityTests.Apply_never_changes_the_state_it_is_given` | A rule editing stored state in place, which would break "a refused action leaves the stored run unchanged" |

### Tested against the packed release, not only the dev server

`run.py serve` builds from `source/` (the dev route). The same browser test was also run against the **released
image** in the Podman pod (`http://127.0.0.1:52252`): [`release/20-browser-completed-run-on-emoji-release.log`](release/20-browser-completed-run-on-emoji-release.log)
(`PASS`, including the emoji checks) and [`release/09-browser-completed-run-on-release.log`](release/09-browser-completed-run-on-release.log).
The old image was tested too: [`release/12-browser-completed-run-on-known-good.log`](release/12-browser-completed-run-on-known-good.log)
(`/play/` 404, as expected).

### What each screenshot shows

| Screenshot | Check it supports |
|---|---|
| `01-start-floor-1.png` | Acceptance 1: a seeded new run (seed 2), turn 0, fog of war, only the start room seen |
| `02-exploring.png` | Acceptance 1: turn 40 of the golden route; seen rooms stay on the map, the log shows fights and pickups |
| `03-ember-warden.png` | Acceptance 1: floor 3, the Warden in view |
| `04-escaped.png` | Acceptance 1: "You escaped Emberdeep!", score 285, every action button disabled, focus on "Start a new run" |
| `05-continued-after-restart.png` | Acceptance 3: the same run (floor 2, turn 85) after the API restart |
| `06-hint-panel.png` | Acceptance 4: a hint shown, the suggested button lit, turn still 0 (nothing applied) |
| `07-grafana-failed-action.png` | Acceptance 5: real local Grafana query for Emberdeep request `req-6c704d8f35bb`, status 500, outcome rejected and trace ID (11 Dec 2026) |

### Secret hygiene and scope

- Checked on 11 Dec 2026: `git ls-files | xargs grep -n -i -E "token|password|secret|apikey|kubeconfig"` finds only
  comments and course text, with no credentials. `runs\` (databases, logs, workspaces) is git-ignored, and no
  kubeconfig or environment file is tracked.
- **Local versus classroom:** the verified game release ran locally (`run.py`, and `release.py` LOCAL RECONCILE
  in Podman). The separate local Kubernetes/Argo CD setup is paused and is not successful deployment evidence
  (section 11).

## Demo script (about 10 minutes)

1. **Play.** `http://127.0.0.1:5055/play/?seed=2`: fog of war, a fight in the log, a potion, the stairs. Mention
   the golden route test (`completed-run.mjs`) that wins with score 285.
2. **Own diff and its BEFORE failure.** `git diff a245c5f --stat` (a245c5f is the supplied starting checkpoint); show `g1-before.log` (`/play/` 404 on `b2f2082`) and
   `g1-after.log` (PASS).
3. **Refused request, unchanged storage.** Walk into a wall: the error box shows `ILLEGAL_ACTION` and the request ID.
   In a terminal, `Invoke-RestMethod http://127.0.0.1:5055/api/sessions/<id>`: the turn has not moved.
4. **Hints use the stored state.** Press **H**: the suggested button lights up and nothing moves. Point at the HTTP
   check that sends a fake `view` in the body and still gets a hint for the stored run.
5. **Image vs database recovery.** Walk through [`release/release-record.md`](release/release-record.md): the first
   candidate failed its check (hint image), was fixed and re-released, was restored to known-good with the
   database kept, then re-selected. Optional live step (author's laptop only, with the release pod running): GET an Emberdeep run on `http://127.0.0.1:52252` that was
   created before the restore. It is still stored.
6. **Own review decision.** [`review-record.md`](review-record.md): three findings fixed with tests that failed first;
   the Task 5 decision about drinking at full health was reversed.

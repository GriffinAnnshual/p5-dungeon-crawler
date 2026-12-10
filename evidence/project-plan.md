# P5 project plan

Team (synthetic IDs, e.g. `p5-team-a`, `learner-01`): `solo` (learner-01, Griffin)
Starting source revision: `a245c5f` (supplied Week 5 checkpoint 10, `prepare.py 10 source`)
Known-good image (from a passing result.json): `localhost/academy-w5-api:known-good-9f1997053d7f`
(imageId `4c76639aabdf…`, `runs/release-baseline/pipeline-9f1997053d7f…/result.json`; built from the
package's own checkpoint, release-workspace commit `9f19970`). This was the baseline check on day one.
The **restore target used in the release** is the same supplied checkpoint, rebuilt in the release workspace:
`localhost/academy-w5-api:known-good-3d9f3c06caa2` (imageId `4beeadf5402f…`, `runs/release/pipeline-3d9f3c06…/result.json`).
It had to be rebuilt there because `release.py select` only accepts images that passed in the same workspace
(see `release/release-record.md`).
Alternative-game adapter available from the facilitator? [ ] yes [x] no: own **Emberdeep** adapter
(a 3-floor dungeon crawler) on board id `emberdeep`, beside the unchanged `reference` board. Instructor
agreement: confirmed by the learner on 5 Dec 2026. Design: `docs/P5-PLAN.md`.

## Baseline on this laptop (before any change)

| Check | Command | Result |
|---|---|---|
| .NET SDK | `dotnet --list-sdks` | `10.0.404` (global.json asks 10.0.100, rollForward latestFeature) |
| HTTP tests | `run.py test --source source --workspace runs\baseline-http` | 27 `ok`, `PASS HTTP integration tests`, exit 0 |
| Rehearsal + browser | `run.py rehearse --source source --workspace runs\baseline-rehearse --hint-mode timeout` | `PASS browser checks`, restart check `ok`, `PASS rehearsal, hint mode timeout` |
| Known-good image | `release.py init` + `pipeline --workspace runs\release-baseline` | `PASS pipeline`, image above. Base image `mcr.microsoft.com/dotnet/aspnet:10.0.2` pulled through the BP mirror `<internal-mirror>/container-images-remote-virtual/dotnet/aspnet:10.0.2` and tagged with its original name |

## Agreed gaps (at most three)

| # | Criterion (observable) | Owner | Timebox | Evidence path | Failing/incomplete observation BEFORE (command + output) |
|---|---|---|---|---|---|
| 1 | **Playable dungeon run with a completed-run state:** the golden route on the reference seed ends with "You escaped", the final score shown, move controls disabled, and any further action returns 409 `GAME_COMPLETE` with the GET unchanged | learner-01 | Thu 30–180 (+ Fri 0–90) | `browser-tests/completed-run.mjs`, `source/Tests/Program.cs`, `source/Rules.Tests/Dungeon/` | `POST /api/sessions {"boardId":"emberdeep"}` on the baseline: no such board (the supplied game is only the 3×3 treasure hunt); `node browser-tests/completed-run.mjs` fails (no `/play/` page) |
| 2 | **Reload and continue:** reloading `/play/` or restarting the API on the same database continues the same run with every field intact; "New run" creates a new session and never deletes storage | learner-01 | Fri 0–90 | `browser-tests/reload-continue.mjs`, restart evidence | Baseline has no dungeon run to continue; `node browser-tests/reload-continue.mjs` fails |
| 3 | **Dungeon hints that never change the game:** the hint server suggests a safe next action for the *stored* state; validation and timeout fall back to a safe action; "hint unavailable" keeps the game playable | learner-01 | Fri 0–90 | `source/hint-server/dungeon-advisor.mjs`, HTTP runner hint checks, 3 human usefulness judgements | The baseline hint server only knows the treasure-hunt rules (`treasure-rules.mjs`) |

At least one gap is a user-visible completion/error/reload improvement with a meaningful automated
acceptance test. Exact command of that test and its expected failure before implementation:

```
node browser-tests/completed-run.mjs http://127.0.0.1:5055
# expected BEFORE: fails, /play/ is not found and "emberdeep" is not a known board
```

## Individual contributions

| Learner | Owned code/test/review contribution | Supplied code it builds on | Help received |
|---|---|---|---|
| learner-01 (solo) | Emberdeep rules (`Rules/Dungeon/`), dungeon API routes (`Api/Dungeon/`), `/play/` page, dungeon hint advisor, rules/HTTP/browser tests, review record | Week 5 checkpoint 10: API plumbing, SQLite store, migration, request IDs, telemetry, hint server, `run.py` / `release.py` | Recorded in `evidence/assistance-record.md` |

## Milestone log (540 minutes)

| Milestone | Planned end | Actual | Output path | Renegotiated? |
|---|---|---|---|---|
| Scope from rehearsal | Thu 30 | 5 Dec: baseline passed (above) | `evidence/project-plan.md` | No |
| Complete one user flow | Thu 120 | 5 Dec: rules, API and `/play/` page; the golden route wins with score 285 (`fcb8fa3`..`5c0e3bc`) | `source/Rules/Dungeon/`, `source/Api/Dungeon/`, `source/Api/wwwroot/play/` | Yes: balance tuned (the spec's numbers gave 3/100 wins; now 52/100), spec updated |
| Integrate and review | Thu 180 | 5 Dec: whole-branch review; 3 findings fixed with tests that failed first; full clean run (`2277a56`..`6de304e`) | `evidence/review-record.md`, `evidence/full-run/` | No |
| Close remaining agreed gaps | Fri 90 | 5 Dec: G1 completed run, G2 reload and continue, G3 dungeon hints; BEFORE fails, AFTER passes (`b2f2082`, `6175f18`) | `browser-tests/`, `evidence/g1-*.log`, `evidence/g2-*.log` | No |
| Diagnose and rehearse recovery | Fri 150 | 5 Dec: restart with the retained database, SAVE_FAILED traced by request ID to `api.log` and Grafana (`872d49e`) | `evidence/restart/`, `evidence/telemetry/` | No |
| Release through prepared workflow | Fri 210 | 5 Dec: candidate released, restored to known-good, re-selected; the first candidate's check caught a hint-image bug (`a89c933`, `3b8047d`). 11 Dec: optional sound effects added; release `5c241f0`, functional check and browser tests PASS. Restored known-good, confirmed retained data, then re-selected final image (`7bc8851`) | `evidence/release/` | Yes: LOCAL RECONCILE; classroom release not required for this submission (learner's decision, 11 Dec 2026) |
| Handover and peer replay | Fri 270 | 5 Dec: handover, evidence index and README written. Peer replay: 11 Dec, Rushwanth Balaji, all steps worked (`evidence/peer-replay.md`) | `evidence/handover.md`, `README.md` | Peer replay complete |
| Demonstrate individually | Fri 330 | Planned for Wednesday 16 Dec 2026 during the project demo | `evidence/handover.md` (demo script) | |
| Repair blockers and reflect | Fri 360 | 11 Dec: P1/P2 feedback applied (purity test, trace at a glance); reflection written | `evidence/evidence-index.md` (revisit plan) | |

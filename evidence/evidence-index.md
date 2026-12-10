# P5 evidence index

Every row below is **runtime evidence from this laptop** (5 Dec 2026), unless it is marked otherwise.
`$W5` is the Week 5 package folder; `run.py` and `release.py` are the package's own runners. Emberdeep replaces
the 3×3 treasure hunt, so criterion 1's "East/East/South/South wins, score 10" is shown with the Emberdeep golden
route (seed 2, 222 recorded actions, score 285). The supplied treasure-hunt checks still run, unchanged.

| # | Acceptance criterion | Exact command(s) | Exit | Sample response / key lines | Evidence path | Limitations |
|---|---|---|---|---|---|---|
| 1 | Playable browser flow ends in a completed run; UI and GET agree | `node browser-tests/completed-run.mjs http://127.0.0.1:5055` on `run.py serve --workspace runs/review-serve`. BEFORE: the same test on commit `b2f2082` | 0 after, 1 before | After: `ok end screen says "You escaped Emberdeep!"`, final score 285, every action button disabled, `PASS completed-run browser test`. Before: `FAIL /play/ loads (HTTP 404)` | [`full-run/browser-completed-run.log`](full-run/browser-completed-run.log), [`g1-before.log`](g1-before.log), [`g1-after.log`](g1-after.log), `screenshots/01`–`04` | Golden route recorded by the rules' AutoPlayer, played by keyboard in Chromium |
| 2 | Malformed, wall, illegal and after-completion actions rejected with status, code and requestId; GET unchanged; own test | `run.py test --source source --workspace runs/review-test` | 0 | `malformed JSON returns 400` (`INVALID_REQUEST`); `move … into a wall returns 409` (`ILLEGAL_ACTION`, message names `WALL`); `drinking at full health returns 409` (`FULL_HP`); `wait after the win returns 409` (`GAME_COMPLETE`); every one is followed by `GET … is unchanged`. 135 checks ok | [`full-run/run-test.log`](full-run/run-test.log); own test: `source/Tests/Program.cs`, block `P5 owned: Emberdeep` | — |
| 3 | Stop and restart with the retained database; same ID; every field kept; explicit migration; New run vs deleting storage | `run.py serve --workspace runs/retained`; `evidence/helpers/restart_check.py before`; Ctrl+C; serve again; `evidence/helpers/restart_check.py after`. `node browser-tests/reload-continue.mjs` | 0 | Session `c0dbe54315974e84b5f7115ea535d944` on floor 2, turn 85, HP 16, score 65, **identical after the restart**. Migration: `Applied migrations: 20261010222958_InitialSessions`, then `No pending migrations`. New run creates a new session and the old one is still stored, unchanged | [`restart/`](restart/), [`g2-after.log`](g2-after.log), [`full-run/browser-reload-continue.log`](full-run/browser-reload-continue.log), `screenshots/05` | Restart driven over HTTP, not by hand (ruling in the review record) |
| 4 | Hint success, validation and timeout fallback; hints use the stored state; no state change; three human judgements | `run.py rehearse --hint-mode success\|validation\|timeout` (3 fresh workspaces); `node --test source/hint-server/` | 0, 0, 0, 0 | `emberdeep hint: source is model` (success), `source is fallback` (validation, timeout); `GET after the hint is unchanged`; a body that sends a fake `view`/`state` is ignored. Node tests 16/16 | [`full-run/rehearse-*.log`](full-run/), [`hint-cases.json`](hint-cases.json), [`hint-judgements.md`](hint-judgements.md) | Simulated model only (no live provider). **Helpfulness judgements: still to be written by the learner** |
| 5 | Failed action's requestId traced through the .NET log and the Grafana data source; response and stored state | `run.py telemetry --source source --workspace runs/telemetry` | 0 | `injected failure: 500 SAVE_FAILED`, `requestId of the failed action: req-633bd18fa8f2`, `PASS request-filtered data-source check`. Emberdeep: `req-e56439f28dfe` in `api.log`, GET after the failure equals the last accepted action | [`telemetry/`](telemetry/), [`restart/emberdeep-save-failed-api-log.txt`](restart/emberdeep-save-failed-api-log.txt) | Action spans carry no `actionType` tag (W5.07 middleware, out of scope) |
| 6 | Review, source commit, pipeline and image identity, configuration revision, ready service, action through the service; restore known-good | `release.py pipeline`, `select --image …`, `sync` (runs `check`) in `runs/release` | 0 (the first candidate's check failed; fixed and re-released) | Final `localhost/academy-w5-api:known-good-49b61b59049a`, imageId `5044ff17…`, source `49b61b5`, configuration `4f00887`, PASS (check-005). Earlier candidate `localhost/academy-w5-api:known-good-3fc56e345d42`, imageId `834b9f34…`, source `3fc56e3`, configuration `c1f6989`, `ready True`, `PASS functional check`. Restore to `…known-good-3d9f3c06caa2`: PASS with the database kept, `/play/` 404 | [`release/release-record.md`](release/release-record.md), [`review-record.md`](review-record.md) | **LOCAL RECONCILE** in a Podman pod, not Argo CD; no classroom cluster |
| 7 | This index, limitations and revisit plan | — | — | — | this file, [`handover.md`](handover.md) | — |

Final release choice after recovery: **image `localhost/academy-w5-api:known-good-49b61b59049a`**
(imageId `5044ff1734379bfeb271f2447b460b73c2014b9b8d60c6fb8a65c06822de5b8a`, source `49b61b5` = `main` `84f40d1`, which adds the emoji avatars) at **configuration revision
`4f00887e945bb260427f8bbf0722bd57e1855238`**. The restore to known-good was done on 5 Dec with the previous candidate; the emoji change touched only
the page, so the restore result stands.

Individual revisit plan (draft, for the learner to confirm or change):

1. Write the three hint helpfulness judgements in `hint-judgements.md`.
2. Classroom (Argo CD) release: not required for this submission (learner's decision, 11 Dec 2026). If it is ever done, also rebuild the classroom hint image from
   `hint-server/Containerfile`.
3. Peer replay: a teammate follows `handover.md` from a clean checkout and records where it was unclear. A rehearsal
   was done on 11 Dec 2026 by a separate AI reader with no prior context (not a substitute for the peer). It
   found 6 gaps (restore only works on the author's laptop, setup placeholders, `npm ci`, a second window,
   own request ID, author-only demo step), all fixed in the handover.
4. P4 was not completed; agree with the instructor whether to revisit it.

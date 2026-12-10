# Release and restore record (acceptance 6)

**LOCAL RECONCILE, not Argo CD.** There is no classroom cluster for this laptop. `release.py sync` ran the selected
image in a local Podman pod (`academy-w5-rel-8c3ce166`, port 52252) with the retained volume
`academy-w5-rel-8c3ce166-data`, using the Recreate strategy. The same `select` / `sync` / `check` commands
drive the classroom route once the facilitator provides `W5_GITOPS_REMOTE`, `W5_ARGOCD_APP` and `W5_SERVICE_URL`.

Workspace: `runs/release` (`release.py init`, 5 Dec 2026). All commands are
`python -B "$W5_PACKAGE/release.py" <step> --workspace runs/release [--image IMAGE]`. Logs are numbered in run order.

## Identities

| What | Value |
|---|---|
| Known-good source commit (supplied checkpoint, untouched) | `3d9f3c06caa2f69028ee1abd45129ebb0e896603` |
| Known-good image | `localhost/academy-w5-api:known-good-3d9f3c06caa2`, imageId `4beeadf5402fa60a69ce223392568680702fe52374181b2c56ea38d21ebf8144` |
| P5 source commit in the release workspace | `3fc56e345d424d39cbaba48fd4fe84e89e3aea08`, carrying `p5/emberdeep` at `a89c933` (the copy was checked identical with `diff -rq`) |
| P5 final image (11 Dec, optional synthesized sound effects) | `localhost/academy-w5-api:known-good-5c241f0862aa`, imageId `2c4d780548e421b9dba3d5cec1f84b2947b75427ee04bd09bfd1aad6d39938c8`, source `5c241f0862aaedc64b76be8b5e20ce308c876461` |
| P5 previous image (11 Dec, emoji avatars) | `localhost/academy-w5-api:known-good-49b61b59049a`, imageId `5044ff1734379bfeb271f2447b460b73c2014b9b8d60c6fb8a65c06822de5b8a`, source `49b61b59049a523fa845797f96b9c0cd29ec3b92` (main `84f40d1`) |
| P5 candidate image (5 Dec) | `localhost/academy-w5-api:known-good-3fc56e345d42`, imageId `834b9f342d4876a71307edb624b67c3981ae9af955984de7b8043c7dfe7950b0` |
| Migration image (pinned by the first selection; P5 adds no migration) | `localhost/academy-w5-api:known-good-cfe4ccd7dfd7`. Every sync printed `No pending migrations. Applied: 20261010222958_InitialSessions` |
| Hint image | `localhost/academy-w5-hint:known-good`, built by `sync` from `runs/release/source/hint-server` |

`release.py` tags **every** passing image `known-good-<commit>`. The P5 candidate's tag says "known-good"
because it passed the pipeline, not because it is the restore target.

## What happened, in order

| # | Step | Result | Log |
|---|---|---|---|
| 1 | `pipeline` on the untouched supplied commit | `PASS pipeline`, known-good image above | [01](01-pipeline-known-good.log) |
| 2 | P5 source copied in and committed (`cfe4ccd`) | 6 modified and 8 new paths | [02](02-release-source-commit.txt) |
| 3 | `pipeline` for `cfe4ccd` | `PASS pipeline` (HTTP tests include `PASS Emberdeep HTTP checks`) | [03](03-pipeline-candidate.log) |
| 4 | `select` and `sync` for `cfe4ccd` | **`FAIL functional check`**: `hint 200, legal direction (None, source None)`. The API answered 503 `HINT_UNAVAILABLE` (`req-410961ac8094`) because the hint container had exited with `ERR_MODULE_NOT_FOUND: /hint/dungeon-advisor.mjs` | [04](04-select-candidate.log), [05](05-sync-candidate-cfe4ccd-FAIL-hint-image.log) |
| 5 | Fix on `p5/emberdeep` (`a89c933`): the hint `Containerfile` now copies `dungeon-advisor.mjs`. A new node test checks that every local import of `server.mjs` is copied (failed before the fix, passes after). The broken hint image's tag was removed so `sync` rebuilds it | node tests 16/16 | `source/hint-server/containerfile.test.mjs` |
| 6 | `pipeline` for `3fc56e3` | `PASS pipeline`, candidate image above | [06](06-pipeline-candidate-2.log) |
| 7 | `select` the candidate (configuration `4ed5429`), `sync` | ready True, runtime image ID `834b9f34…`; **`PASS functional check`** (retained session equal, create, East, GET, legal hint, no state change) | [07](07-select-candidate-2.log), [08](08-sync-candidate-2.log) |
| 8 | Browser tests against the released pod | `PASS keyboard-access`, `PASS completed-run` (the golden route wins with score 285 on the released image) | [09](09-browser-keyboard-access-on-release.log), [09](09-browser-completed-run-on-release.log) |
| 9 | **Restore:** `select` the known-good image (configuration `502c288`), `sync` | runtime image ID `4beeadf5…`; `PASS functional check`; the retained session `8bbfbb7d…` is still equal. The database was kept | [10](10-select-known-good.log), [11](11-sync-known-good.log) |
| 10 | Browser test against the restored image | `FAIL /play/ loads (HTTP 404)`, as expected: the known-good image has no Emberdeep | [12](12-browser-completed-run-on-known-good.log) |
| 11 | Re-`select` the candidate (configuration `c1f6989`), `sync` | runtime image ID `834b9f34…`; `PASS functional check` | [13](13-select-final-candidate.log), [14](14-sync-final-candidate.log) |
| 12 | 11 Dec: the emoji avatars commit copied in (`49b61b5`, only `render.js` and `play.css` changed); the first `pipeline` failed at the image stage because the Podman machine was not answering after a laptop restart (machine restarted, nothing removed) | `FAIL pipeline at stage 'image'`, then `PASS pipeline` | [16](16-pipeline-emoji.log), [17](17-pipeline-emoji-retry.log) |
| 13 | `select` the emoji image (configuration `4f00887`), `sync` | runtime image ID `5044ff17…`; `PASS functional check` (check-005) | [18](18-select-emoji.log), [19](19-sync-emoji.log) |
| 14 | Browser test on the emoji release | `PASS completed-run`, including the player 🧙, stairs 🪜 and Warden 👹 | [20](20-browser-completed-run-on-emoji-release.log) |
| 15 | `pipeline` for `5c241f0`, adding optional synthesized sound effects | `PASS pipeline`; image `localhost/academy-w5-api:known-good-5c241f0862aa`, imageId `2c4d7805…` | [21](21-pipeline-sound-effects-result.json) |
| 16 | Select the sound-effects image (configuration `8078b77`), then `sync` | runtime image ID `2c4d7805…`; `PASS functional check`, check-006 | [22](22-sound-effects-deployment.json), [23](23-sound-effects-check.json) |
| 17 | Browser tests on the sound-effects release | `PASS completed-run`, `reload-continue`, `keyboard-access` and `sound-effects` | [browser-completed-run-on-sound-release.log](browser-completed-run-on-sound-release.log), [browser-reload-continue-on-sound-release.log](browser-reload-continue-on-sound-release.log), [browser-keyboard-access-on-sound-release.log](browser-keyboard-access-on-sound-release.log), [browser-sound-effects-on-release.log](browser-sound-effects-on-release.log) |
| 18 | **Restore after the sound-effects candidate:** select the supplied known-good image (configuration `fe32eff`), then `sync` | runtime image ID `4beeadf5…`; `PASS functional check`, prior session still equal (check-007); `/play/` returns 404 as expected on the baseline | [24](24-known-good-restore-deployment.json), [25](25-known-good-restore-check.json) |
| 19 | Re-select the sound-effects image (configuration `7bc8851`), then `sync` | runtime image ID `2c4d7805…`; `PASS functional check`, check-008; final release restored after the recovery exercise | [26](26-final-sound-effects-deployment.json), [27](27-final-sound-effects-check.json) |

## Final release choice

**Image `localhost/academy-w5-api:known-good-5c241f0862aa`** (imageId
`2c4d780548e421b9dba3d5cec1f84b2947b75427ee04bd09bfd1aad6d39938c8`, source commit
`5c241f0862aaedc64b76be8b5e20ce308c876461`), at **configuration revision
`7bc88512a62ff62a6247f70871740f08485e1ef1`** (deployment record `deployment-008.json`, check
`check-008.json`: PASS). It adds optional synthesized sound effects to the emoji-avatar image and is the
selected image after the restore exercise.

The restore target, if this release has to be backed out, is `localhost/academy-w5-api:known-good-3d9f3c06caa2`:
`select --image` that tag, then `sync`. Step 9 shows this works and keeps the database.

## What the release taught

- **Image recovery and data recovery are different things.** Swapping the image back did not change the stored
  sessions. Both images read the same `Sessions` table, and no migration was added or rolled back.
- **The local test route did not catch a packaging bug.** `run.py` starts node from the source folder, so a
  module the image never copied still passed every test. Only the release check, which runs the real
  images, showed it. The new Containerfile test now catches this class of bug before a release.
- **Classroom route:** not required for this submission (learner's decision, 11 Dec 2026). If it is ever used, the classroom's prebuilt `academy-w5-hint` image must be rebuilt from this
  source (`hint-server/Containerfile`), or Emberdeep hints will return 503 there.

Not shown here: a GET of an Emberdeep run created before the restore and fetched after it. This is part of
the demo script in the handover.

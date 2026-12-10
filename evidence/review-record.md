# Review record: Emberdeep (P5)

**What was reviewed.** This was an AI-assisted simulated review, not a human or peer review. Its scope was
bounded to the whole branch `p5/emberdeep` from the plan commit `5845670` to the browser tests
`6175f18`: rules, API, hint advisor, game page and tests (`git diff --stat main`: 63 files). The reviewer was an
AI code reviewer (Claude) started with a fresh context. It got the diff, the spec (`docs/P5-PLAN.md`), the plan
and the list of decisions made during the build. It was not given the author's own view of the code.

**How findings were handled.** Each finding was graded by what a player would actually get if it shipped, not
by whether the spec mentions it. Important findings were fixed in one pass. Each fix started with a test that
failed, then the code change that made it pass, then the full suite. Minor findings are recorded below and
deferred.

## Findings fixed

| # | Where | Concern | What a player would get | Resolution | Proof |
|---|---|---|---|---|---|
| 1 | `source/Api/wwwroot/play/game.js`, keydown handler | The page-wide shortcuts took Space and Enter even when a button had focus | Tabbing to **Hint** and pressing Space spent a turn waiting. Enter on a move button tried to take the stairs and showed an error. On the end screen a keyboard-only player could not press **New run** | Shortcuts are skipped when a button or link has focus. The end screen moves focus to its New run button | `browser-tests/keyboard-access.mjs`: 6 FAIL before, 9/9 ok after (commit `d38d3e7`) |
| 2 | `source/Rules/Dungeon/DungeonRules.cs`, `use` | Drinking a potion at full health was accepted. It healed 0 and used up the potion. The list of permitted actions never offered it | A wasted potion from a stray `Q` or a direct API call | `Apply` rejects it with `FULL_HP` (409 `ILLEGAL_ACTION`); the potion is kept. Spec 4.4 row added | `ProgressionTests.Drinking_at_full_hp_is_rejected_FULL_HP_and_keeps_the_potion` and `ViewTests.Every_accepted_action_is_permitted` (100 cases) failed first. Over HTTP: a short recorded route (`fixtures/emberdeep-full-hp.json`, seed 9) ends at full health with a potion, and the drink returns 409 with the GET unchanged (commit `2277a56`) |
| 3 | `source/hint-server/dungeon-advisor.mjs`, success strategy | The simulated model sent the player to known stairs before fighting or collecting | Following the hints reaches the Ember Warden under-levelled, so the hint makes the game harder to win. Graded Important, not Minor, because it works against what a hint is for | Same order as the AutoPlayer that proves the balance: exit (once the boss is down), nearest visible monster, nearest seen item, unexplored area, then the stairs | 4 new tests in `dungeon-advisor.test.mjs` failed first; 15/15 after (commit `f616051`) |

## Findings deferred (Minor)

| # | Concern | Why it waits |
|---|---|---|
| 4 | A bump into a wall shows the red error box with the code and request ID | Acceptance item 2 asks for the code and request ID to be shown on a refused action. A softer style for rule refusals is a design change |
| 5 | The whole message log is read out again by screen readers after every action | The log is a live region. Announcing only the new line needs a separate "latest message" element |
| 6 | **New run** has no "are you sure?" | Nothing is lost: the old run stays stored and can be fetched by its ID |
| 7 | Action spans have no `actionType` tag | The span middleware is owned by W5.07. Changing it is out of scope for P5 (decision recorded in Task 13) |
| 8 | Sight is not always symmetric: the line from A to B can differ from B to A | Rare, at diagonal corners. A monster may see the player a turn before the player sees it |
| 9 | Test gaps: seed 0 is not tested over HTTP; no re-GET of the reference session after it refuses a dungeon action | Seed 0 is covered by the rules tests (edge seeds). The refusal path is supplied code and is already covered by the supplied checks |

## Decisions that changed during the review

- **Drinking at full health.** During Task 5 I decided to allow it, because the rules had no reason code for it.
  The review showed this wastes a potion and disagrees with the permitted list, so the decision was reversed.
- **How FULL_HP is proved over HTTP.** The first version checked it inside the golden-route replay. The test run
  showed the golden route never holds a potion at full health, so the check never ran and the suite failed on
  "the full-health rejection was exercised". It now uses its own short recorded route, pinned by
  `Rules.Tests/Dungeon/FullHpRouteTests`.

## Clean full run after the fixes

Fresh workspaces, all from the commit after the last fix. Logs are in [`full-run/`](full-run/).

| Run | Command | Result |
|---|---|---|
| HTTP integration | `run.py test --workspace runs/review-test` | exit 0, 135 checks ok, `PASS run.py test` ([log](full-run/run-test.log)) |
| Rehearsal, success | `run.py rehearse --hint-mode success` | exit 0, 152 ok, `PASS browser checks`, hint source `model` ([log](full-run/rehearse-success.log)) |
| Rehearsal, validation | `run.py rehearse --hint-mode validation` | exit 0, 152 ok, hint source `fallback` ([log](full-run/rehearse-validation.log)) |
| Rehearsal, timeout | `run.py rehearse --hint-mode timeout` | exit 0, 152 ok, hint source `fallback` ([log](full-run/rehearse-timeout.log)) |
| Rules | `dotnet test source/Rules.Tests` | 3464 / 3464 passed ([log](full-run/dotnet-test-rules.log)); 3554 / 3554 after the purity tests on 11 Dec ([log](full-run/dotnet-test-rules-with-purity.log)) |
| Hint advisor | `node --test hint-server/` | 15 / 15 passed ([log](full-run/node-test-hint-server.log)); 16 / 16 after the release added the Containerfile test ([log](full-run/node-test-hint-server-after-release-fix.log)) |
| Browser: completed run | `node browser-tests/completed-run.mjs` on `runs/review-serve` | `PASS`; screenshots 01–04 re-taken ([log](full-run/browser-completed-run.log)) |
| Browser: reload and continue | `node browser-tests/reload-continue.mjs` | `PASS` ([log](full-run/browser-reload-continue.log)) |
| Browser: keyboard access | `node browser-tests/keyboard-access.mjs` | `PASS` ([log](full-run/browser-keyboard-access.log)) |

Every exit code is in [`full-run/exit-codes.txt`](full-run/exit-codes.txt). The three hint cases were collected
again after fix 3 ([`hint-judgements.md`](hint-judgements.md)).

## My review decision (learner-01, 11 Dec 2026)

Yes, I agree with all three fixes. They prevent keyboard controls from doing the wrong thing, stop players wasting
a potion, and make the hints more useful.

I'd fix asymmetric sight first (deferred minor 8). It could let a monster see the player before the player sees the
monster, which feels unfair.

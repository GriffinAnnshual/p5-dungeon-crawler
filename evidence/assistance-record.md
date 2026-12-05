# Assistance record (P5)

| Help | From | What it covered | What I did |
|---|---|---|---|
| Coding assistant | Claude Code (in VS Code) | Wrote the design and plan drafts, the rules, API, page, hint advisor, tests and the evidence documents, and ran the test and release commands | Chose the game and its scope; approved the design (`docs/P5-PLAN.md`) and the plan; set up the laptop (SDK, `prepare.py`, Playwright) and ran the Task 0 commands; reviewed the results; I demonstrate and explain the work |
| Code review | A separate Claude review pass with a fresh context | Whole-branch review; findings and decisions in `review-record.md` | Fixes were made with tests that failed first; the deferred items are listed |
| Instructor | Course instructor | Agreement to build an own game instead of the supplied adapter | Confirmed on 5 Dec 2026 |

The game itself uses no live AI: hints come from a simulated model in `source/hint-server/` with no provider and
no keys.

Still mine to do: the three hint helpfulness judgements (`hint-judgements.md`), the peer replay and the demo.

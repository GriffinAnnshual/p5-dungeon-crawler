# Assistance record (P5)

## What I decided and did

- Chose to build my own game (Emberdeep, a dungeon crawler) instead of using the supplied adapter, and agreed
  this with the instructor on 5 Dec 2026.
- Set the scope: three floors, fog of war, a boss, hints, reload and continue. Approved the design
  (`docs/P5-PLAN.md`) and the implementation plan before any code was written.
- Set up the laptop and ran the setup commands: the .NET SDK, `prepare.py`, Playwright.
- Reviewed the results as they came in, played the game, asked for changes (emoji avatars), and decided to
  merge.
- Judged the hints' helpfulness myself (`hint-judgements.md`).
- I run the demo and explain the work.

## Help I received

| Help | From | What it covered |
|---|---|---|
| AI coding assistant | Claude Code and Copilot SDK (in VS Code) | Drafted the design and plan; wrote code, tests, evidence documents and telemetry helper; ran tests and release commands, under my direction |
| Code review | A separate Claude review pass | Whole-branch review; findings and decisions in `review-record.md` |
| Instructor | Course instructor | Agreement to build my own game |

The game itself uses no live AI: hints come from a simulated model in `source/hint-server/`, with no provider
and no keys.

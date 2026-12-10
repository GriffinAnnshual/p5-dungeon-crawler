# Emberdeep browser tests

Four Playwright tests that play the real `/play/` page in Chromium. They use the course's pinned
Playwright (1.61.0) from the Week 5 package, so nothing new is installed.

| Test | Gap | What it proves |
|---|---|---|
| `completed-run.mjs` | G1 | The golden route on the reference seed, played by keyboard, ends with "You escaped Emberdeep!", the recorded score, and every action button disabled. A further action is 409 `GAME_COMPLETE` and the stored run is unchanged. Five key presses with no waiting send only one request (no action is applied twice) |
| `keyboard-access.mjs` | review fix | Space or Enter on a focused button presses that button (Space on Hint gives a hint and takes no turn; Enter on a move button moves). When a run ends, focus moves to the end screen's New run button, and Enter starts a new run |
| `reload-continue.mjs` | G2 | After 6 actions a reload shows the same session and every HUD field equal to the stored run. New run starts a different session on floor 1 and the old run is still stored, unchanged |
| `sound-effects.mjs` | Game design 2.3 | Sound is off until enabled; gameplay stays silent while off; enabling it plays original synthesized effects for an action and a hint |

## Run them (PowerShell)

Start a server first (any `run.py serve`), then, in a second window:

```powershell
$env:W5_BROWSER_DIR = "$env:W5_PACKAGE\browser"      # where npm ci installed Playwright
node browser-tests\completed-run.mjs http://127.0.0.1:5055
node browser-tests\reload-continue.mjs http://127.0.0.1:5055
node browser-tests\sound-effects.mjs http://127.0.0.1:5055
```

Each prints `ok`/`FAIL` lines, ends with `PASS …` or `FAIL … (n)`, and exits with the number of failed checks.
Set `$env:SCREENSHOT_DIR = "screenshots"` to also save screenshots from `completed-run.mjs`.

# Emberdeep

A three-floor dungeon crawler, built as the P5 project on the Week 5 academy game service. You explore by
lantern light, fight rats and goblins, collect gold and potions, and escape only after the Ember Warden falls.
The server runs every rule; the browser only draws what the server confirms.

![The first floor: lantern light, a potion, a rat, gold and the stairs](screenshots/01-start-floor-1.png)

| | |
|---|---|
| ![Exploring the first floor](screenshots/02-exploring.png) | ![The Ember Warden on floor 3](screenshots/03-ember-warden.png) |
| ![The end screen after escaping](screenshots/04-escaped.png) | ![A hint: the suggested move is lit and nothing moves](screenshots/06-hint-panel.png) |

## How to play

You are 🧙. Rats 🐀 and goblins 👺 roam the floors; gold 💰, potions 🧪 and a blade 🗡️ lie about. Arrow keys or WASD move. Walk into a monster to attack it. Space waits a turn, Q drinks a potion, Enter takes the
stairs and H asks for a hint. You see only what your lantern reaches (6 tiles, blocked by walls); rooms you have
seen stay on the map. Every run is seeded: `/play/?seed=2` always gives the same dungeon.

- **Floors 1 and 2:** find the stairs (🪜). Monsters get tougher; floor 2 hides a blade (+2 attack).
- **Floor 3:** the Ember Warden (👹) guards the way out, which stays sealed until it falls. It hits hard every third turn.
- **Score:** gold, plus 10 per monster defeated, plus 100 for the Warden.
- **Levels:** at 10 and 25 experience you gain 5 health and 1 attack.

## Run it

Needs the Week 5 package (`$env:W5_PACKAGE`), the .NET 10 SDK, Python 3.12+ and Node 22+. From this folder:

```powershell
& $py -B "$env:W5_PACKAGE\run.py" serve --source source --workspace runs\retained --hint-mode success
# open http://127.0.0.1:5055/play/   (the treasure hunt is still at http://127.0.0.1:5055/)
```

## Test it

```powershell
dotnet test source\Rules.Tests                                        # 3464 rules tests
node --test source\hint-server\                                       # 16 hint advisor tests
& $py -B "$env:W5_PACKAGE\run.py" test --source source --workspace runs\<new folder>      # HTTP checks
& $py -B "$env:W5_PACKAGE\run.py" rehearse --source source --workspace runs\<new folder> --hint-mode timeout
$env:W5_BROWSER_DIR = "$env:W5_PACKAGE\browser"
node browser-tests\completed-run.mjs http://127.0.0.1:5055            # with serve running
node browser-tests\reload-continue.mjs http://127.0.0.1:5055
node browser-tests\keyboard-access.mjs http://127.0.0.1:5055
```

## What is where

| Path | What it holds |
|---|---|
| `source/Rules/Dungeon/` | The game rules in pure C#: seeded floor generator, combat, monster turns, line of sight, permitted actions, the player's view |
| `source/Api/Dungeon/` | Emberdeep sessions on the existing routes and `Sessions` table, the error contract, hints |
| `source/Api/wwwroot/play/` | The game page |
| `source/hint-server/dungeon-advisor.mjs` | Dungeon hints: simulated model, legality gate, safe fallback |
| `source/Rules.Tests/Dungeon/`, `source/Tests/Program.cs`, `browser-tests/` | Rules tests, HTTP checks, browser tests |
| `source/fixtures/emberdeep-golden.json` | The golden route: 222 actions that win seed 2 with score 285 |
| `docs/P5-PLAN.md` | The design |
| `evidence/` | Acceptance evidence: [index](evidence/evidence-index.md), [handover](evidence/handover.md), [review](evidence/review-record.md), [release](evidence/release/release-record.md) |

Everything else in `source/` is the supplied Week 5 checkpoint. The treasure hunt and its checks are unchanged.

## Limitations

- The release ran as a **local reconcile** in Podman. A classroom (Argo CD) release is not required for this submission (learner's decision, 11 Dec 2026).
- Hints come from a **simulated** model (no live AI provider, no keys). They are always legal, but not always the
  best move.
- Minor issues deferred from review are listed in [`evidence/review-record.md`](evidence/review-record.md).

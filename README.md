# Emberdeep

**A small dungeon crawler you play in your browser.** You explore three dark floors by lantern light, fight rats
and goblins, and collect gold and potions. The way out only opens once you've beaten the Ember Warden on the
bottom floor.

![The first floor: your lantern lights the room, with a potion, a rat, gold and the stairs nearby](screenshots/01-start-floor-1.png)

---

## How to play

You are the wizard 🧙. Your lantern only lights up what's near you, and walls block it. Rooms you've already
visited stay on your map.

| Key | What it does |
|---|---|
| Arrow keys or W A S D | Move. Walk into a monster to attack it |
| Space | Wait one turn |
| Q | Drink a potion (heals up to 8 health) |
| Enter | Go down the stairs 🪜 when you're standing on them |
| H | Ask for a hint. It suggests a move but never makes it for you |

Use the **Sound: off** button to enable optional, quiet sound effects for actions, hints and important events.
Sound is off by default and starts only after you turn it on.

**The journey**
- **Floors 1 and 2:** find the stairs down. Rats 🐀 and goblins 👺 roam about. Pick up gold 💰 and potions 🧪.
  Floor 2 hides a blade 🗡️ that makes you hit harder.
- **Floor 3:** the Ember Warden 👹 guards the exit 🚪. It hits extra hard every third turn, so heal before you
  run low.
- **Getting stronger:** beating monsters gives you experience. At 10 and 25 experience you level up and get more
  health and a stronger attack.
- **Score:** your gold, plus 10 for every monster beaten, plus 100 for the Warden.

**Tip:** explore each floor before going down. If you rush to the stairs you'll be too weak for the Warden. Save
a potion for floor 3.

Every dungeon is built from a number called a *seed*, and the same seed always builds the same dungeon. To play
the same one as a friend, open `/play/?seed=2`.

| | |
|---|---|
| ![Exploring the first floor](screenshots/02-exploring.png) | ![Facing the Ember Warden on floor 3](screenshots/03-ember-warden.png) |
| ![The end screen after escaping](screenshots/04-escaped.png) | ![A hint: the suggested move lights up, and nothing moves until you choose](screenshots/06-hint-panel.png) |

---

## Getting started

These steps are for Windows, using PowerShell. The first time takes about 10 minutes.

### What you need

| Tool | Version | What it's for |
|---|---|---|
| [.NET SDK](https://dotnet.microsoft.com/download) | 10 | Builds and runs the game server |
| [Node.js](https://nodejs.org/) | 22 or newer | Runs the hint helper |
| [Git](https://git-scm.com/) | any recent version | Downloads the code |
| A web browser | Edge, Chrome or Firefox | To play |

### Step 1: Download the code

```powershell
git clone https://github.com/GriffinAnnshual/p5-dungeon-crawler.git
cd p5-dungeon-crawler
```

### Step 2: Build the game

```powershell
dotnet build source\Academy.slnx -c Release
```

It should finish with `Build succeeded`.

### Step 3: Create the save file (only once)

Your runs are saved in a small database file. This step creates it.

```powershell
mkdir saves -Force
cd source\Api
$env:STORE = "sqlite"; $env:GAME_DB = "..\..\saves\game.db"
dotnet bin\Release\net10.0\Api.dll --migrate
cd ..\..
```

You should see `Applied migrations: …`.

### Step 4: Start the hint helper (window 1)

```powershell
cd source
$env:HINT_PORT = "5056"; $env:HINT_MODE = "success"
node hint-server\server.mjs
```

Leave this window open.

### Step 5: Start the game server (window 2)

Open a **second** PowerShell window in the `p5-dungeon-crawler` folder, then run:

```powershell
cd source\Api
$env:STORE = "sqlite"; $env:GAME_DB = "..\..\saves\game.db"; $env:HINT_URL = "http://127.0.0.1:5056"
dotnet bin\Release\net10.0\Api.dll --urls http://127.0.0.1:5055
```

Leave this window open too.

### Step 6: Play

Open **http://127.0.0.1:5055/play/** in your browser.

- **To stop:** press Ctrl+C in both windows.
- **Your progress is kept.** Next time, repeat steps 4 and 5 and you'll carry on where you left off.
- **To start again,** press **New run** in the game. Old runs stay saved; nothing is deleted.

### If something goes wrong

| Problem | Fix |
|---|---|
| You see letters instead of pictures | Your browser is showing an old copy of the page. Press **Ctrl+F5** |
| "Address already in use" | Another program is using port 5055 or 5056. Close it, or use different numbers in steps 4 and 5 (and change `HINT_URL` to match) |
| Hints say "unavailable" | The hint helper in window 1 isn't running. The game still works without it |
| `dotnet` or `node` isn't recognised | Install it (see "What you need"), then open a new PowerShell window |

---

## How it works (the simple version)

```
   Your browser                   Game server (C#)                  Hint helper (Node.js)
 ┌──────────────┐  "move east"  ┌──────────────────────┐  "what's   ┌──────────────────────┐
 │ draws the    │ ────────────► │ the referee: checks  │  a good    │ suggests a sensible  │
 │ map, buttons │               │ each move against    │  move?"    │ next move, using only│
 │ and health   │ ◄──────────── │ the rules, then      │ ─────────► │ what the player can  │
 └──────────────┘  what you can │ saves the result     │ ◄───────── │ see                  │
                   now see      └──────────┬───────────┘   a hint   └──────────────────────┘
                                           │
                                    ┌──────▼──────┐
                                    │  save file  │
                                    │  (SQLite)   │
                                    └─────────────┘
```

- **The server is the referee.** The browser never decides anything. It sends your move; the server checks it
  against the rules, moves the monsters, saves the result and sends back what you can now see. So you can't cheat
  by changing the page, and the game is the same in every browser.
- **You only see what your character sees.** The server sends just the tiles your lantern has lit. The rest of
  the dungeon stays hidden, even if someone looks inside the page.
- **A refused move changes nothing.** Walk into a wall and the server says no, and your saved game stays exactly
  as it was.
- **Hints are only advice.** The hint helper suggests a move, the server checks it's allowed, and nothing happens
  until you choose. If the helper is slow or gives a bad answer, you get a safe backup suggestion instead.
- **Your run survives a restart.** Reloading the page, closing the browser or restarting the server all carry on
  the same run, because it lives in the save file, not in the browser.

**Built with:** C# and ASP.NET Core (game server and rules), SQLite with Entity Framework Core (saves), plain
HTML, CSS and JavaScript with no framework (the game page), and Node.js (hint helper). Tests use xUnit, Node's
built-in test runner and Playwright.

---

## Running the tests

```powershell
dotnet test source\Rules.Tests     # about 3,500 checks of the game rules
node --test source\hint-server\    # the hint helper's checks
# With a running server and the course's pinned Playwright installed:
node browser-tests\sound-effects.mjs http://127.0.0.1:5055
# With W5_PACKAGE set, collect a real Emberdeep request trace through Grafana:
python -B evidence\helpers\telemetry_emberdeep_check.py --workspace runs\telemetry-emberdeep
```

The rules tests include a full recorded playthrough that must always win with the same score, and a check that
the rules never change a saved game by mistake. The browser tests in `browser-tests/` play the real page in a
browser; see [`browser-tests/README.md`](browser-tests/README.md).

## Grafana and deployment evidence

Grafana and Loki run locally in Podman. The screenshot below was captured on 11 December 2026 after
an injected Emberdeep save failure. Filtering by request ID `req-6c704d8f35bb` shows the action's
HTTP status `500`, outcome `rejected` and trace ID. A separate GET confirmed the saved state was unchanged.
The supplied dashboard is titled "Hint request evidence", but this record is an Emberdeep game action.

![Local Grafana showing the failed Emberdeep action filtered by request ID](screenshots/07-grafana-failed-action.png)

The [evidence index](evidence/evidence-index.md) links the previously recorded API logs, action spans and
[Grafana query result](evidence/telemetry/emberdeep-grafana-query.json).
The [release and restore record](evidence/release/release-record.md) documents the local Podman deployment
and recovery with retained storage. A separate [local Kubernetes and Argo CD attempt](evidence/local-kubernetes.md)
created a ready kind cluster, but Argo CD image downloads failed certificate verification.
Setup is paused pending facilitator/IT guidance, with Argo CD workloads scaled to zero.
**Emberdeep has not been deployed through Kubernetes/Argo CD**; the Podman release is not evidence of that.

## What's in this repository

| Folder | What's inside |
|---|---|
| `source/Rules/Dungeon/` | The game rules: building floors, fighting, monsters, line of sight, levelling up |
| `source/Api/` | The game server; `wwwroot/play/` is the page you play on |
| `source/hint-server/` | The hint helper |
| `source/Rules.Tests/`, `source/Tests/`, `browser-tests/` | Automated tests |
| `screenshots/` | The pictures in this README |
| `docs/` | The original design |
| `evidence/` | Course evidence: test logs, the release record, the handover and the review |

## About this project

Emberdeep is my Project 5 for the BP Software Engineering Academy. It's built on the course's Week 5 starter: a
small "treasure hunt" game service, which still works unchanged at `http://127.0.0.1:5055/`. Emberdeep adds a
second, bigger game to the same service, using the same server, the same save file and the same rules for
refusing bad moves.

For assessors, start with the [evidence index](evidence/evidence-index.md) and the [handover](evidence/handover.md).
Help I received is recorded in [`evidence/assistance-record.md`](evidence/assistance-record.md).

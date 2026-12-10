# P5 plan: "Emberdeep", a playable dungeon crawler on the Week 5 integration

Status: **approved by the instructor** (5 Dec 2026; recorded in `evidence/project-plan.md`). Owner: Griffin (solo, no partner assigned).
Sources: P5 README and learner manual (`SharePoint-Drive/Week 5/04. Projects/p5/`), P5 project slides
(`SharePoint-Drive/Project Slides/P5-…pptx.txt`, slides 64–82), the supplied package
(`SharePoint-Drive/Week 5/Assests/integrated-release/`).

Items marked **[my call]** are proposals that can be changed; everything else comes from the course or from
decisions already made.

---

## 1. Intent

The instructor's guidance for P5: *"it is not a normal project"*: the game must be **really playable**, like
the full Ludo game another group built, with good backend logic, a properly structured codebase and a good
frontend.

The goal is a dungeon crawler that someone would actually play for 10–20 minutes, built on the Week 5
architecture so that every P5 acceptance item (playable flow, rejections, persistence, hints, telemetry,
release and recovery, handover) is demonstrated **with this game** instead of the 3×3 treasure hunt.

**Success looks like:** a reviewer opens the page, plays a full run (explore, fight, die or win), reloads and
continues the same run, and can then follow the handover to build, test, release and restore it themselves.

## 2. Goals, non-goals, anti-goals

**Goals**
* A complete, replayable game loop: start → explore 3 floors → boss → win, or die → new run.
* All game logic in pure, tested C# (`Rules`), called by the API; the browser never decides an outcome.
* Server-authoritative state saved in SQLite after every accepted action; reload continues the same run.
* A frontend with a proper game feel: tiled map, fog of war, HUD, message log, keyboard controls.
* Every P5 acceptance item evidenced with real runs (section 6).

**Non-goals** (excluded by the P5 brief: "do not expand to authentication, multiplayer, a new database,
provider or platform")
* Accounts or logins, online multiplayer, leaderboards across users.
* A new database (stays SQLite + EF Core), a live AI model (stays simulated), a new deploy platform.
* Real-time play, physics, sound engine, procedural art.

**Anti-goals** (would count as failure even if it "works")
* Game rules in the browser (JavaScript deciding hits, damage or legality).
* A game that only works on one fixed path, so it isn't really replayable.
* Breaking the supplied boundaries: error contract, request IDs, explicit migration, hint hand-off, release recipe.
* Claims without runtime evidence ("do not claim a pass from code inspection").

## 3. Constraints from the course

| Constraint | Source | What it means here |
|---|---|---|
| Keep the supplied boundaries (C# rules, session routes, migration, storage transaction, hint hand-off, collector, HTTP runner, container recipe, GitOps adapter) | README "What is supplied"; slide 69 | The dungeon replaces the *game*, not the *plumbing* |
| The package supports only the treasure-hunt contract; another game needs its own browser/API/rule/hint adapter, agreed at planning | README; slide 67 notes | **Get the instructor's agreement first** (section 9, item 1). This plan builds that adapter |
| At most three gaps, each with criterion → owner → timebox → evidence path, and a failing "before" observation | README "Agree bounded scope"; slide 70 | Section 5 frames the work as three gaps |
| At least one user-visible completion/error/reload improvement with an automated acceptance test | same | Gap 1 (completed run) and its browser test |
| Deterministic actions; compare responses with an independent GET | README "Runnable working path"; slide 74 | Seeded random numbers stored in the state; every test re-reads via GET |
| No live model, credentials or BP environment | README | Hints stay simulated (success / validation / timeout) |
| A facilitator setup failure is not a successful deployment | slide 71 notes | Local reconcile is labelled as local, not classroom |

## 4. The game: Emberdeep [my call, option B "short roguelike run, kept tight"]

### 4.1 One run

* **3 floors**, each a 21×15 grid of rooms and corridors, generated from a **seed** stored in the session.
  Floor 3 holds the boss room. The same seed always produces the same dungeon.
* The player starts on floor 1 with 20 HP, attack 3, defence 1, level 1.
* **Win:** defeat the boss (the Ember Warden) and step onto the exit. **Lose:** HP reaches 0. Either ends the
  run; "New run" starts a new session with a new seed (never deletes or edits the old one).
* **Score:** gold picked up + 10 per monster defeated + 100 for the boss, shown live and on the end screen.

### 4.2 Actions (one action = one turn; monsters act after every accepted player action)

| Action | Body | Effect |
|---|---|---|
| Move | `{ "type": "move", "direction": "north\|east\|south\|west" }` | Step to the next tile. Moving **into a monster attacks it** (bump-to-attack) |
| Wait | `{ "type": "wait" }` | Skip a turn (monsters still act) |
| Use item | `{ "type": "use", "item": "potion" }` | Drink a potion: +8 HP, up to max HP |
| Descend | `{ "type": "descend" }` | Only on the stairs tile: go to the next floor |

Picking up gold, potions and the weapon upgrade happens automatically when you step on them.

### 4.3 Monsters and items

| Monster | HP | Attack | Behaviour |
|---|---|---|---|
| Rat (floors 1–2) | 4 | 2 | Moves randomly; attacks when next to you |
| Goblin (floors 1–3) | 7 | 3 | Chases you when it can see you |
| Ember Warden (boss, floor 3) | 30 | 4 (defence 1) | Chases; every 3rd turn a stronger hit (8) |

**Balance tuning (5 Dec 2026, during the build):** with the first numbers (Warden attack 5, defence 2;
floor 3 with 3 goblins and 1 potion) a simple automatic player won only 3 of 100 seeds, dying on floor 3
in 86. Tuned to Warden attack 4, defence 1, and floor 3 with 2 goblins and 2 potions: the same player
wins about half of seeds 1-100. A test keeps it at 40 or more, so the game stays winnable.

| Item | Effect |
|---|---|
| Gold pile | +5–15 score |
| Potion | Carried (max 3); `use` heals 8 |
| Ember blade (one per run, floor 2) | Attack +2 |

**Combat:** damage = attacker's attack − defender's defence, minimum 1; a seeded 10% chance of a critical hit
(×2). XP from kills; level up at 10 / 25 XP (+5 max HP, +1 attack).

### 4.4 Rejections (the existing error contract, unchanged)

| Situation | HTTP | Code | Stored state |
|---|---|---|---|
| Broken JSON, unknown type or direction, missing item | 400 | `INVALID_REQUEST` | unchanged |
| Move into a wall or off the map | 409 | `ILLEGAL_ACTION` (reason `WALL` / `EDGE` in the message) | unchanged |
| `use` with no potions, `descend` when not on the stairs | 409 | `ILLEGAL_ACTION` (reason `NO_ITEM` / `NOT_ON_STAIRS`) | unchanged |
| `use` at full health (added after review: it would waste a potion and a turn) | 409 | `ILLEGAL_ACTION` (reason `FULL_HP`) | unchanged |
| Any action after the run ended | 409 | `GAME_COMPLETE` | unchanged |
| Unknown session | 404 | `NOT_FOUND` | — |
| Injected save failure (`TRAINING_FAILURES=1`) | 500 | `SAVE_FAILED` | unchanged (transaction) |

### 4.5 What the browser is allowed to see

The server returns only tiles the player has **seen** (fog of war); hidden monsters and unexplored rooms
never leave the server. This is the real reason the server must own the state: the page cannot cheat because
it never has the full map.

### 4.6 Screen

```
+-----------------------------------------------+  +-------------------------+
| ###########        Floor 2 of 3               |  | Emberdeep               |
| #.....#...#                                   |  | HP  ██████████░░  15/20 |
| #..@..+...#   g                               |  | ATK 5   DEF 1   LVL 2   |
| #.....#...#                                   |  | XP  12/25               |
| ###+###.###   (dim = seen before,             |  | Gold 34   Score 74      |
|    #    ...    blank = never seen)            |  | Potions ● ● ○           |
|                                               |  | [Hint]                  |
+-----------------------------------------------+  +-------------------------+
| > You hit the goblin for 4. The goblin hits you for 2.                     |
| > You found a potion.                                                       |
+-----------------------------------------------------------------------------+
  Arrow keys / WASD move · Space wait · Q drink potion · > descend
```

End screen: "You escaped Emberdeep!" or "You fell on floor 2", with score, floor, kills, turns and a
**New run** button. Move controls are disabled once the run is over.

### 4.7 The fixed reference seed

For tests and the acceptance evidence a **reference seed** (for example `seed: 1`) is used, with a documented
"golden route": a list of actions that is known to win, with a known final score. This replaces the
course's "East/East/South/South wins with score 10" for this game (acceptance item 1) and gives fixtures
that can be recorded once and checked every run.

## 5. The work as three gaps (P5 format: criterion → owner → timebox → evidence path)

| # | Criterion (observable) | Owner | Timebox | Evidence path | Failing observation BEFORE |
|---|---|---|---|---|---|
| G1 | **Playable dungeon run with a completed-run state:** the golden route on the reference seed ends with "You escaped", the final score shown, move controls disabled, and any further action returns 409 `GAME_COMPLETE` with the GET unchanged | Griffin | Thu 30–180 (+ Fri 0–90) | `browser-tests/completed-run.mjs`, `Tests/Program.cs`, `Rules.Tests/` | The supplied game is a 3×3 treasure hunt; the dungeon test fails (no `/api/sessions` dungeon board, no end screen) |
| G2 | **Reload and continue:** reloading the page or restarting the API on the same database continues the same run with every field intact; "New run" creates a new session and never deletes storage | Griffin | Fri 0–90 | `browser-tests/reload-continue.mjs`, restart evidence | Before: the page has no "continue" flow for a dungeon run |
| G3 | **Dungeon hints that never change the game:** the hint server suggests a safe next action for the *stored* state; validation and timeout fall back to a safe action; a clear "hint unavailable" message keeps the game playable | Griffin | Fri 0–90 | `hint-server/`, HTTP runner hint checks, 3 human usefulness judgements | Before: the hint server only knows the treasure-hunt rules |

**[my call]** G1 is large because it contains the new rules, API adapter and frontend. The P5 brief says to
renegotiate if a gap proves too big: the fallback is section 8.

## 6. P5 acceptance items mapped to Emberdeep

| # | Course acceptance item (slides 79–80) | How Emberdeep shows it |
|---|---|---|
| 1 | Playable browser flow through C# rules; win with score 10; UI and GET agree | Golden route on the reference seed wins with its documented score; end screen and `GET /api/sessions/{id}` show the same state |
| 2 | Malformed, wall and completed actions rejected; status/code/requestId; unchanged GET; **own test** | `{` → 400; wall → 409 `ILLEGAL_ACTION`; action after the win → 409 `GAME_COMPLETE`; each followed by a GET equal to before. Own tests in `Tests/Program.cs` and `browser-tests/` |
| 3 | Stop/restart with the database retained; original ID; every field; explicit migration; New run vs deleting storage | `run.py serve` stopped and restarted on the same workspace; the same session ID loads mid-run (floor, HP, map seen, monsters, inventory). Migration stays explicit (`--migrate`) |
| 4 | Hint success + validation + timeout fallback; authoritative state; no mutation; **3 human judgements** | `--hint-mode success\|validation\|timeout`; the API forwards only the stored state; the hint is display-only; three usefulness judgements recorded separately |
| 5 | Failed action requestId through .NET logging and Grafana | `run.py telemetry`: the injected `SAVE_FAILED` requestId found in `api.log`, `action-spans.jsonl` and the Grafana data source |
| 6 | Review, source commit, pipeline/image identity, configuration revision, ready Service; restore known-good without resetting storage | `release.py init → pipeline → select → sync → check`; then restore the known-good image and keep the database. Labelled **local reconcile** (no classroom cluster) |
| 7 | Evidence index with exact commands, exits, sample responses, honest limitations | `evidence-index.md` |
| Demo | Playthrough; own diff + expected failure; rejected request → unchanged storage; authoritative hint state; image vs database recovery; own review decision | Practised from the demo script in the handover |

## 6a. Two boards: the reference game stays [my call]

The supplied tools outside `source/` are hard-wired to the reference game: `run.py` (`test`, `rehearse`,
`telemetry`) and `release.py check` create a session with `boardId: "reference"` and post `move east`, and
`browser/rehearse.mjs` plays the 3×3 page (East/South/South). So the API serves **two boards**:

* `reference`: the supplied treasure hunt, unchanged, so every supplied check, the telemetry `SAVE_FAILED`
  injection and the release check keep working exactly as the course expects (and acceptance item 1's
  "win with score 10" can still be shown literally).
* `emberdeep`: the new game, at `/play/`, which is what all of my own tests cover.

The supplied scripts are not edited. The supplied browser checker opens the site root (`/`) and expects the
3×3 page, so the reference page **stays at `/`** (plus one link to the game) and Emberdeep is served at
**`/play/`**. **[my call, corrected during planning: the checker always loads `/`, so Emberdeep cannot take the
root without editing the supplied checker.]** The README and demo open `/play/` directly.

## 7. Architecture

```
browser (Api/wwwroot: canvas/grid renderer, HUD, log, keys)
   │  POST /api/sessions {boardId:"emberdeep", seed?}      GET /api/sessions/{id}
   │  POST /api/sessions/{id}/actions {type, ...}          POST /api/sessions/{id}/hint
   ▼
ASP.NET Core API (Api/Routes.cs: parse → load → rules → save → respond; request IDs; errors)
   ├──► C# rules (Rules/: pure functions, seeded RNG, no I/O)
   ├──► SQLite via EF Core (Sessions table; StateJson holds the whole dungeon state; schema unchanged)
   ├──► hint server (hint-server/: simulated model, validation, fallback; receives stored state only)
   └──► telemetry (action spans → collector → Loki → Grafana)
```

### What changes compared with the supplied package

| Area | Supplied | Emberdeep |
|---|---|---|
| `run.py`, `release.py`, `browser/rehearse.mjs`, `prepare.py` | Hard-wired to `reference` | **Unchanged**; they keep exercising the reference board (section 6a) |
| `Rules/Models.cs`, `Rules.cs` | Treasure-hunt records, 60-line `Evaluate` | Dungeon records (`DungeonState`, `Floor`, `Monster`, `Item`, `Player`), generator, combat, monster turns, visibility; split into small files |
| `Rules.Tests/` | Fixture parity F01–F11 | xUnit tests per rule area + recorded dungeon fixtures (reference seed) |
| `Api/Contracts.cs`, `Routes.cs` | One reference board; `move` only | Two boards (`reference` unchanged + `emberdeep`); Emberdeep action types `move/wait/use/descend`; fog-of-war view; same error contract. `POST /api/sessions { boardId: "emberdeep", seed? }`: an optional integer seed (used by tests and the golden route); without it the server picks a random seed and stores it **[my call: single-player and local, so a chosen seed is not a fairness problem]** |
| `Api/GameDb.cs`, migration | `Sessions(SessionId, BoardId, StateJson)` | **Unchanged** (the dungeon state is stored as JSON) |
| `Api/wwwroot/` | 3×3 table | The game screen in section 4.6 |
| `hint-server/` | Treasure rules copied in JS | Reference board: unchanged. Emberdeep: a dungeon-aware advisor that receives the stored state plus the **permitted actions computed by the C# rules** (so rules are not duplicated in JavaScript). **[my call]** The hint envelope keeps its shape `{ hint: { action, explanation } \| null, source, requestId }`, but for Emberdeep `action` may be any action shape the actions route accepts (`move`, `wait`, `use`, `descend`). Validation checks the suggested action is one of the permitted actions; the fallback is the first permitted action in a fixed order (`use` potion if HP ≤ 30%, else the first permitted move N/E/S/W, else `descend`, else `wait`) |
| `Tests/Program.cs` | Treasure HTTP flow | Dungeon HTTP flow: create, golden-route steps, rejections, GET comparisons, `SAVE_FAILED` |
| `browser-tests/` | Supplied checker only | `completed-run.mjs`, `reload-continue.mjs` |
| Telemetry, collector, Grafana, Containerfile, `release.py`, `gitops/` | — | Unchanged; action spans gain the action type |

## 8. Phased plan (with dependencies between phases)

Times are working estimates, not the course clock; the course milestones are in the right-hand column.
**[my call]** Phases 1–3 are realistically more than the course's 150 minutes. The plan treats the course
milestones as checkpoints for evidence and expects extra working time for the game itself. If only course time is
available, start straight away with the one-floor fallback below and record that in `project-plan.md`.

| Phase | Work | Depends on | Done when | Course milestone |
|---|---|---|---|---|
| **0. Setup** | Install .NET 10 SDK; confirm instructor approval; copy the package with `prepare.py 10`; baseline `run.py test` and `rehearse`; record starting revision and known-good image; `git init` + branch | — | Baseline passes on this laptop; plan section in `project-plan.md` filled | Thu 0–30 |
| **1. Rules engine** | Models, seeded RNG, floor generator, movement + walls, combat, monsters, items, levels, stairs, boss, win/lose, visibility; tests first for each | 0 | `dotnet test Rules.Tests` green; golden route recorded for the reference seed | Thu 30–120 |
| **2. API adapter** | New board id, action parsing (400s), rule results → 200/409, fog-of-war view, unchanged storage and telemetry | 1 | `Tests/Program.cs` dungeon flow passes via `run.py test` | Thu 30–120 |
| **3. Frontend** | Map renderer, HUD, log, keyboard, end screen, New run, continue on reload, hint panel | 2 | Golden route playable by hand; G1 browser test passes | Thu 120–180 |
| **4. Review checkpoint** | Bounded self-review of the diff; fixes; re-run in a new workspace | 1–3 | Review findings recorded, tests green | Thu 120–180 |
| **5. Hints** | Dungeon advisor in `hint-server/`; success / validation / timeout; 3 usefulness judgements | 2 | `rehearse --hint-mode timeout` passes; G3 evidence | Fri 0–90 |
| **6. Reload + restart** | G2 browser test; stop/restart `serve` on the same workspace | 2, 3 | Same session ID continues mid-run | Fri 0–90 |
| **7. Diagnosis** | `run.py telemetry`; trace the `SAVE_FAILED` requestId to `api.log` and Grafana | 2 | Acceptance item 5 recorded | Fri 90–150 |
| **8. Release + restore** | `release.py` workflow; known-good first; candidate; select/sync/check; restore known-good, keep the database | 4–7 | Final release choice recorded | Fri 150–210 |
| **9. Handover + evidence** | `handover.md` (11 sections), `evidence-index.md`, README with screenshots | 8 | Peer replay completed by Rushwanth on 11 Dec 2026 (`evidence/peer-replay.md`) | Fri 210–270 |
| **10. Demo + reflect** | Practise the individual demo; revisit plan | 9 | Demo script rehearsed | Fri 270–360 |

**Fallback if time runs short** (the brief: "keep a small playable slice; renegotiate explicitly"): ship
**1 floor + boss** first (phases 1–3 for floor 1 only), complete phases 5–10 on that, then add floors 2–3.
Record the renegotiation in `project-plan.md`.

## 9. Dependencies

### 9.1 Decisions and approvals (blocking)

1. **Instructor agreement** to replace the reference game with Emberdeep (the brief requires the alternative
   adapter to be agreed at planning).
2. **.NET 10 SDK installed** (not on this laptop: `dotnet --list-sdks` is empty; only runtimes are present).

### 9.2 Tools on this laptop

| Tool | Course pin | Status here | Used for |
|---|---|---|---|
| .NET SDK | 10.0 | **Missing** (Company Portal / IT) | Build, test, run, publish |
| Python | 3 | 3.14.8 at the full path (`python` is the Store stub) | `prepare.py`, `run.py`, `release.py` |
| Node.js | 22.23.2 | 26.x installed | Hint server, browser tests |
| Git | any | 2.55 | Source control |
| Podman | 5 | Running (`podman-machine-default`) | Release images, Loki/Grafana |
| Playwright + Chromium | 1.61.0 | Not yet installed in `integrated-release/browser` | Browser checks (`rehearse`) and own browser tests |

### 9.3 Packages (restored from NuGet / npm)

| Package | Version | Project |
|---|---|---|
| Microsoft.EntityFrameworkCore.Sqlite | 10.0.12 | Api |
| OpenTelemetry.Extensions.Hosting | 1.19.0 | Api |
| Microsoft.NET.Test.Sdk / xunit / xunit.runner.visualstudio | 17.14.1 / 2.9.3 / 3.1.4 | Rules.Tests |
| playwright | 1.61.0 | browser checks |

Risk: package downloads may be blocked or hit certificate errors on the BP network. Check with the first
`dotnet build`; if it fails, record the error and ask IT/the facilitator for the approved package source.

### 9.4 Container images (pulled through the BP mirror `dml.bpglobal.com/container-images-remote-virtual/…` and tagged)

| Image | Used by |
|---|---|
| `mcr.microsoft.com/dotnet/aspnet:10.0.2` | API image (`Containerfile`) |
| `docker.io/library/node:22.23.2-alpine` | Hint server image |
| `docker.io/grafana/loki:3.5.5`, `docker.io/grafana/grafana:12.1.1` | `run.py telemetry` |

### 9.5 Classroom-only (not required for this submission)

Kubernetes cluster, Argo CD and the classroom Git daemon (`W5_GITOPS_REMOTE`, `W5_ARGOCD_APP`,
`W5_SERVICE_URL`) were not available. The learner chose not to perform a classroom release for this submission
on 11 Dec 2026. `release.py sync` ran a **labelled local reconcile** on Podman, and the evidence says so.

### 9.6 If the instructor does not approve Emberdeep

The P5 brief's rule applies: use the supplied reference integration for the Week 5 engineering (phases 5–10 on
the treasure hunt, with three small gaps on it), and keep Emberdeep's C# rules and tests as a **separate
artefact** that is not claimed as integrated.

## 10. Deliverables

* Source repo `p5-dungeon-crawler/` (git, base commit = supplied checkpoint, work on a branch, then `main`).
* `project-plan.md`, `evidence-index.md`, `handover.md` (course templates, filled).
* Tests: `Rules.Tests/` (xUnit), `Tests/Program.cs` (HTTP), `browser-tests/*.mjs` (Playwright).
* Logs and records from `run.py` / `release.py` workspaces, the Grafana query, screenshots, README.
* Honest records of help received and what remains pending (individual demo planned for 16 Dec 2026; P4 not done).

## 11. Left to the builder

File layout inside `Rules/`, exact generator algorithm (rooms + corridors), monster stat tuning within the
ranges above, colours and tile art (simple shapes or text glyphs, original), keyboard mapping details,
the exact golden route and its score (recorded from the reference seed once the generator is fixed).

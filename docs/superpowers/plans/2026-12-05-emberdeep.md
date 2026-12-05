# Emberdeep Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a playable three-floor dungeon crawler ("Emberdeep", board id `emberdeep`) to the Week 5 integrated release, with pure C# rules, the existing API/SQLite/hint/telemetry plumbing, a game page at `/play/`, and P5 evidence.

**Architecture:** Pure rules in `Rules/Dungeon/` (seeded, no I/O) → dungeon routes in `Api/Dungeon/` that reuse the session URLs, error contract, request IDs and the same `Sessions` table (state as JSON) → a plain-JS game page in `Api/wwwroot/play/` → a dungeon advisor in `hint-server/`. The supplied reference treasure hunt stays fully working at `/` so the supplied `run.py`, `release.py` and browser checker keep passing unchanged.

**Tech Stack:** .NET 10 (ASP.NET Core minimal API, EF Core SQLite 10.0.12, OpenTelemetry 1.19.0), xUnit 2.9.3, Node.js 22+ (hint server, Playwright 1.61.0 browser tests), plain ES modules in the browser, Python 3 course scripts, Podman.

**Spec:** `p5-dungeon-crawler/docs/P5-PLAN.md` (approved 5 Dec 2026). Executors read both.

## Global Constraints

- Target `net10.0`; add **no new NuGet or npm packages** (only those already in the supplied projects).
- **No schema change:** `Sessions(SessionId, BoardId, StateJson)` and the `InitialSessions` migration stay as supplied; Emberdeep rows use `BoardId = "emberdeep"`.
- External JSON is camelCase (`SessionMapping.Json` = `JsonSerializerDefaults.Web`).
- Error body is always `{ code, message, requestId }`; codes: 400 `INVALID_REQUEST`, 404 `NOT_FOUND`, 409 `ILLEGAL_ACTION`, 409 `GAME_COMPLETE`, 500 `SAVE_FAILED`, 503 `HINT_UNAVAILABLE`.
- The reference board (`boardId: "reference"`), its routes' behaviour, `run.py`, `release.py`, `prepare.py` and `browser/rehearse.mjs` are **not changed**; the reference page stays at `/`.
- `Rules` has no HTTP, storage, clock or `System.Random`: all randomness comes from the seeded `Rng` stored in the state; no function mutates its inputs.
- Same seed + same actions ⇒ identical states (determinism is tested).
- Hints are display-only: the hint route never saves state.
- No authentication, multiplayer, new database, live model or new deploy platform.
- Commands on this laptop: `python` is the Store stub, so use `$PY` = `C:\Users\6374qe\AppData\Local\Programs\Python\Python314\python.exe`; `W5_PACKAGE` = `…\SWE Training\SharePoint-Drive\Week 5\Assests\integrated-release` (read-only).

## Review Focus

1. **A reference session and an Emberdeep session in the same database**: each GET/action/hint must use its own board's logic; a reference ID must never be read as a dungeon (and vice versa). → Task 8, test `reference and emberdeep sessions coexist`.
2. **Fast repeated key presses** in the browser: only one action in flight; extra presses are ignored while busy, so no action is applied twice. → Task 10, browser test step "held key".
3. **The turn the player kills the boss / dies**: the player's attack resolves first; a monster killed this turn does not act; HP ≤ 0 after monster turns ⇒ `lost`, even if the player scored that turn. → Task 5 tests.
4. **Spawn collisions**: no monster or item on the start tile, stairs, exit, a wall, or another entity; no monster in the first room. → Task 2 test over seeds 1–200.
5. **Bad seeds**: `seed` that is a string, a float or out of `int` range ⇒ 400; negative and zero seeds are valid and deterministic. → Task 8 HTTP checks.

---

## File structure (repo `p5-dungeon-crawler/`)

| Path | Responsibility |
|---|---|
| `source/` | Output of `prepare.py 10` (supplied checkpoint, git base) + all code changes below |
| `source/Rules/Dungeon/Models.cs` | Records: `Pos`, `FloorMap`, `Monster`, `Item`, `Player`, `DungeonState`, `DungeonAction`, `DungeonResult`, `DungeonView` |
| `source/Rules/Dungeon/Rng.cs` | Seeded xorshift32 |
| `source/Rules/Dungeon/Catalog.cs` | All tuning numbers (stats, counts, thresholds) in one place |
| `source/Rules/Dungeon/Generator.cs` | Floor generation from (seed, floor number) |
| `source/Rules/Dungeon/Combat.cs` | Damage and critical hits |
| `source/Rules/Dungeon/MonsterTurns.cs` | Monster behaviour per turn |
| `source/Rules/Dungeon/Visibility.cs` | Field of view and seen tiles |
| `source/Rules/Dungeon/DungeonRules.cs` | `NewRun`, `Apply`, `PermittedActions`, `View` |
| `source/Rules.Tests/Dungeon/*.cs` | xUnit tests per area + `TestDungeons` (ASCII-art builder) + `AutoPlayer` |
| `source/fixtures/emberdeep-golden.json` | Recorded winning route for the reference seed |
| `source/Api/Dungeon/DungeonContracts.cs` | `DungeonSession`, `DungeonEnvelope`, `IDungeonStore`, `DungeonBoard`, reason → code mapping |
| `source/Api/Dungeon/DungeonStores.cs` | `MemoryDungeonStore`, `SqliteDungeonStore` |
| `source/Api/Dungeon/DungeonRoutes.cs` | Create / get / act / hint handlers for `emberdeep` |
| `source/Api/Routes.cs`, `Registrations.cs`, `HintClient.cs`, `wwwroot/index.html` | Small dispatch / registration / link additions only |
| `source/Api/wwwroot/play/{index.html,game.js,render.js,api.js,play.css}` | The game page |
| `source/hint-server/dungeon-advisor.mjs` (+ route in `server.mjs`) | Simulated dungeon hints, validation, fallback |
| `source/Tests/Program.cs` | Supplied HTTP checks + a new `// >>> P5 owned: Emberdeep` block |
| `browser-tests/{completed-run.mjs,reload-continue.mjs}` | Playwright acceptance tests |
| `docs/`, `evidence/`, `README.md` | Plan, P5 templates (`project-plan.md`, `evidence-index.md`, `handover.md`), records, screenshots |
| `runs/` (git-ignored) | One new `run.py` / `release.py` workspace per attempt |

---

### Task 0: Setup and baseline

**Files:**
- Create: `p5-dungeon-crawler/.gitignore` (`runs/`, `**/bin/`, `**/obj/`, `node_modules/`), `evidence/project-plan.md`, `evidence/evidence-index.md`, `evidence/handover.md` (copied from `Week 5/04. Projects/p5/starter/`)

**Interfaces:**
- Produces: `source/` (supplied checkpoint 10), base commit, branch `p5/emberdeep`, recorded known-good result.

- [ ] **Step 1: Check the SDK.** Run `dotnet --list-sdks`. Expected: a `10.0.x` line. If empty, stop: install the .NET 10 SDK via Company Portal / IT first.
- [ ] **Step 2: Copy the checkpoint.** From `p5-dungeon-crawler/`: `& $PY "$env:W5_PACKAGE\prepare.py" 10 source`. Expected: `source/` with `Api/`, `Rules/`, `Tests/`, `hint-server/`.
- [ ] **Step 3: Baseline HTTP test.** `& $PY "$env:W5_PACKAGE\run.py" test --source source --workspace runs\baseline-http`. Expected: exit 0, all `ok` lines. If NuGet restore fails, record the error in `evidence/project-plan.md` and ask IT/the facilitator for the approved package source (do not change package sources yourself).
- [ ] **Step 4: Browser checker.** In `$env:W5_PACKAGE\browser`: `npm ci`, then `npx playwright install chromium`. Then `run.py rehearse --source source --workspace runs\baseline-rehearse --hint-mode timeout`. Expected: exit 0; browser lines `ok` (not `SKIP browser`).
- [ ] **Step 5: Known-good image.** `release.py init --workspace runs\release-baseline`, then `pipeline`. Record the image tag/ID from `result.json` as **known-good** in `project-plan.md`. If images fail to pull, pull them through `dml.bpglobal.com/container-images-remote-virtual/…` and tag with the original names (spec 9.4).
- [ ] **Step 6: Git.** `git init -b main`, add `.gitignore` + `source/` + `docs/` + `evidence/`, commit `"Supplied Week 5 checkpoint 10 (baseline)"`, then `git switch -c p5/emberdeep`. Fill `project-plan.md`: team `solo`, starting revision = this commit, known-good image, adapter = "own Emberdeep adapter (instructor agreement: record date)", gaps G1–G3 with their BEFORE observations (spec section 5).
- [ ] **Step 7: Commit** `"P5 plan: scope, gaps and baseline evidence"`.

### Task 1: Dungeon models and seeded RNG

**Files:**
- Create: `source/Rules/Dungeon/Models.cs`, `source/Rules/Dungeon/Rng.cs`, `source/Rules/Dungeon/Catalog.cs`
- Test: `source/Rules.Tests/Dungeon/RngTests.cs`

**Interfaces:**
- Produces (namespace `Academy.Rules.Dungeon`):
  - `record Pos(int X, int Y)`
  - `record FloorMap(int Number, int Width, int Height, IReadOnlyList<string> Rows)`: tiles `'#'` wall, `'.'` floor, `'>'` stairs, `'E'` exit
  - `record Monster(string Id, string Kind, Pos Pos, int Hp, int MaxHp, int Attack, int Defence, int Xp)`: `Kind` ∈ `rat | goblin | warden`
  - `record Item(string Id, string Kind, Pos Pos, int Amount)`: `Kind` ∈ `gold | potion | blade`
  - `record Player(Pos Pos, int Hp, int MaxHp, int Attack, int Defence, int Level, int Xp, int Potions, bool HasBlade)`
  - `record DungeonState(int Seed, uint Rng, int Turn, FloorMap Floor, Player Player, IReadOnlyList<Monster> Monsters, IReadOnlyList<Item> Items, IReadOnlyList<string> Seen, int Gold, int Kills, int Score, bool BossDefeated, string Status, IReadOnlyList<string> Log)`: `Seen` rows of `'0'/'1'`; `Status` ∈ `playing | won | lost`; `Log` = newest last, max 8 lines
  - `record DungeonAction(string? Type, string? Direction, string? Item)`
  - `record DungeonResult(bool Accepted, string? Reason, DungeonState State)`
  - `record DungeonView(int Floor, int Width, int Height, IReadOnlyList<string> Rows, IReadOnlyList<string> Visible, Player Player, IReadOnlyList<Monster> Monsters, IReadOnlyList<Item> Items, int Gold, int Kills, int Score, int Turn, bool BossDefeated, string Status, IReadOnlyList<string> Log)`
  - `static class Rng { uint FromSeed(int seed, int salt); (int Value, uint State) Next(uint state, int maxExclusive); }`
  - `static class Catalog` with the spec 4.1–4.3 numbers: width 21, height 15, floors 3; player start HP 20 / ATK 3 / DEF 1; rat 4/2/0 xp 3; goblin 7/3/1 xp 5; warden 30/5/2 xp 0, heavy hit 8 every 3rd turn; potion heal 8, max 3 carried; blade +2 ATK; gold 5–15; level thresholds 10 and 25 XP (+5 max HP and HP, +1 ATK); score = gold + 10 × kills + 100 if boss defeated; view radius 6; crit chance 1 in 10 (×2).

- [ ] **Step 1: Write the failing tests** in `RngTests.cs`:
  - `Same_seed_gives_same_sequence`: two runs of 100 `Next(…, 1000)` from `FromSeed(42, 1)` are equal.
  - `Different_salts_give_different_sequences`: `FromSeed(42,1)` vs `FromSeed(42,2)` first 10 values differ somewhere.
  - `Values_are_in_range`: 10 000 draws of `Next(s, 7)` all in `0..6`, and each value appears at least once.
  - `Zero_and_negative_seeds_work`: `FromSeed(0,1)` and `FromSeed(-5,1)` are non-zero states and deterministic.
- [ ] **Step 2: Run** `dotnet test source/Rules.Tests --filter RngTests`. Expected: FAIL (type `Rng` not found).
- [ ] **Step 3: Implement** the records, `Catalog` constants, and `Rng`: xorshift32 (`x ^= x << 13; x ^= x >> 17; x ^= x << 5`); `FromSeed` mixes seed and salt (for example `(uint)seed * 2654435761u ^ (uint)salt * 40503u`), replacing a zero state with `0x9E3779B9`; `Next` returns `(int)(next % (uint)maxExclusive)`.
- [ ] **Step 4: Run** the same command. Expected: 4 passed. Also `dotnet test source/Rules.Tests`: all supplied fixture-parity tests still pass.
- [ ] **Step 5: Commit** `"Rules: dungeon models, catalog and seeded RNG"`.

### Task 2: Floor generator

**Files:**
- Create: `source/Rules/Dungeon/Generator.cs`
- Test: `source/Rules.Tests/Dungeon/GeneratorTests.cs`

**Interfaces:**
- Consumes: Task 1 records, `Rng`, `Catalog`.
- Produces: `record GeneratedFloor(FloorMap Map, Pos Start, IReadOnlyList<Monster> Monsters, IReadOnlyList<Item> Items)`; `static GeneratedFloor Generator.Generate(int seed, int floorNumber)` (floor 1–3; `ArgumentOutOfRangeException` otherwise). Monster IDs `m{floor}-{n}`, item IDs `i{floor}-{n}`, warden ID `warden`.

- [ ] **Step 1: Write the failing tests:**
  - `Same_seed_and_floor_give_identical_floors` (seeds 1, 7, 99; deep-equal by value).
  - `Different_seeds_give_different_maps` (seeds 1 vs 2, floor 1: `Rows` differ).
  - `Map_is_21_by_15_with_wall_border` (every row length 21, 15 rows, first/last row and column all `'#'`).
  - `Every_floor_tile_is_reachable_from_start` (BFS over non-`'#'` tiles from `Start` covers all of them), seeds 1–200, floors 1–3.
  - `Floors_1_and_2_have_one_stairs_and_no_exit; Floor_3_has_one_exit_no_stairs_and_the_warden`.
  - `Counts_match_catalog`: floor 1 = 3 rats + 1 goblin, 3 gold + 1 potion; floor 2 = 2 rats + 3 goblins, 3 gold + 2 potions + 1 blade; floor 3 = 3 goblins + warden, 2 gold + 1 potion.
  - `Nothing_spawns_on_start_stairs_exit_walls_or_another_entity; No_monster_in_the_first_room` (seeds 1–200, all floors). *(Review Focus 4)*
  - `Gold_amounts_are_5_to_15`.
- [ ] **Step 2: Run** `dotnet test source/Rules.Tests --filter GeneratorTests`. Expected: FAIL (`Generator` not found).
- [ ] **Step 3: Implement `Generator.Generate`** with `Rng.FromSeed(seed, floorNumber)`: place 4–6 non-overlapping rectangular rooms (3–6 wide, 3–5 tall, 1-tile gap) by bounded retries; carve L-shaped corridors joining room *i* to room *i+1* (horizontal then vertical, order chosen by RNG); `Start` = centre of room 0; floors 1–2: `'>'` at the centre of the last room; floor 3: the last room is the boss room, warden at its centre, `'E'` one tile inside its far wall; scatter monsters (rooms ≥ 1) and items (any room) on free floor tiles.
- [ ] **Step 4: Run** the tests. Expected: all pass.
- [ ] **Step 5: Commit** `"Rules: seeded floor generator"`.

### Task 3: New run, movement, walls, pickups, rejections

**Files:**
- Create: `source/Rules/Dungeon/DungeonRules.cs`
- Test: `source/Rules.Tests/Dungeon/TestDungeons.cs` (helper), `MovementTests.cs`

**Interfaces:**
- Consumes: Task 1–2.
- Produces:
  - `static DungeonState DungeonRules.NewRun(int seed)`: floor 1 from `Generator`, `Rng = Rng.FromSeed(seed, 100)`, `Turn 0`, `Status "playing"`, `Seen` computed (Task 6 fills in visibility; until then all `'0'`), log `["You enter Emberdeep."]`.
  - `static DungeonResult DungeonRules.Apply(DungeonState state, DungeonAction? action)`. Reasons (in this precedence): `GAME_COMPLETE`, `INVALID_ACTION` (null action, unknown type, `move` without a known direction, `use` with item ≠ `"potion"`), `EDGE`, `WALL`, `NO_ITEM`, `NOT_ON_STAIRS`. A rejection returns `Accepted false` and a **copy equal to the input**. An accepted action increments `Turn`.
  - Test helper `TestDungeons.Build(string[] art, …)`: `@` player, `#` wall, `.` floor, `>` stairs, `E` exit, `r`/`g`/`W` monsters, `$` gold (amount 10), `!` potion, `/` blade → a `DungeonState` with catalog stats, `Rng` from seed 1, all seen.

- [ ] **Step 1: Write the failing tests** (`MovementTests`):
  - `NewRun_starts_on_floor_1_with_catalog_stats` (HP 20/20, ATK 3, DEF 1, level 1, potions 0, status `playing`, turn 0, floor 1).
  - `NewRun_is_deterministic` (same seed ⇒ equal states).
  - `Move_onto_floor_moves_one_tile_and_counts_a_turn` (`["#####","#@..#","#####"]`, east ⇒ player (2,1), turn 1).
  - `Move_into_wall_is_rejected_WALL_and_state_unchanged`; `Move_off_map_is_rejected_EDGE` (player on an open border tile of a small art map).
  - `Wait_is_accepted_and_counts_a_turn`.
  - `Unknown_type_missing_direction_bad_item_and_null_are_INVALID_ACTION`.
  - `Use_with_no_potions_is_NO_ITEM; Descend_off_stairs_is_NOT_ON_STAIRS`.
  - `Stepping_on_gold_adds_gold_and_score_and_removes_it`; `Stepping_on_potion_adds_one_up_to_3` (with 3 already: the potion stays on the floor, log says the bag is full); `Stepping_on_blade_adds_2_attack_once`.
  - `Apply_never_mutates_its_input` (serialise the input with `JsonSerializer` before and after accepted and rejected calls; strings equal).
  - `Actions_after_won_or_lost_are_GAME_COMPLETE`.
- [ ] **Step 2: Run** `dotnet test source/Rules.Tests --filter MovementTests`. Expected: FAIL (`DungeonRules` not found).
- [ ] **Step 3: Implement** `NewRun` and `Apply` for validation, move/wait/pickups and the rejection order above (monster turns, combat, descend and win/lose come in Tasks 4–5; until then `Apply` skips them).
- [ ] **Step 4: Run** the tests. Expected: all pass.
- [ ] **Step 5: Commit** `"Rules: new run, movement, pickups and rejections"`.

### Task 4: Combat and monster turns

**Files:**
- Create: `source/Rules/Dungeon/Combat.cs`, `source/Rules/Dungeon/MonsterTurns.cs`
- Modify: `source/Rules/Dungeon/DungeonRules.cs` (bump-to-attack; monster phase after every accepted action except `descend`)
- Test: `source/Rules.Tests/Dungeon/CombatTests.cs`

**Interfaces:**
- Produces: `static (int Damage, bool Critical, uint Rng) Combat.Hit(int attack, int defence, uint rng)`: damage `max(1, attack − defence)`, ×2 on a 1-in-10 roll. `static (Player Player, IReadOnlyList<Monster> Monsters, uint Rng, IReadOnlyList<string> Log) MonsterTurns.Run(FloorMap map, Player player, IReadOnlyList<Monster> monsters, int turn, uint rng)`. Monsters act in ID order; a monster next to the player (4-neighbour) attacks; otherwise goblins and the warden step one tile to reduce Manhattan distance when they can see the player (`Visibility.CanSee`, Task 6; until then: within radius 6), trying the larger axis first; rats step in a random free direction. Monsters never enter walls, the stairs, the exit or another monster's tile. The warden's hit is 8 instead of its attack on turns where `turn % 3 == 0`.

- [ ] **Step 1: Write the failing tests:**
  - `Hit_is_attack_minus_defence_minimum_1`, `Critical_doubles_damage` (find an `rng` value whose first roll is a crit and one that is not; assert both).
  - `Moving_into_a_monster_attacks_and_does_not_move` (`["#####","#@g.#","#####"]`, east ⇒ player still (1,1), goblin HP 7 − damage).
  - `Killing_a_monster_removes_it_adds_xp_kills_and_10_score`.
  - `Adjacent_monster_hits_the_player_after_the_players_action`.
  - `Killed_monster_does_not_act_that_turn` *(Review Focus 3)*.
  - `Goblin_chases_a_visible_player; Rat_moves_randomly_but_deterministically` (same seed ⇒ same rat path).
  - `Monsters_never_enter_walls_stairs_exit_or_each_other`.
  - `Warden_heavy_hit_every_third_turn`.
- [ ] **Step 2: Run** `dotnet test source/Rules.Tests --filter CombatTests`. Expected: FAIL.
- [ ] **Step 3: Implement** `Combat.Hit`, `MonsterTurns.Run`, and wire both into `Apply`.
- [ ] **Step 4: Run** all `Rules.Tests`. Expected: all pass.
- [ ] **Step 5: Commit** `"Rules: combat and monster turns"`.

### Task 5: Potions, levels, stairs, boss, win and lose

**Files:**
- Modify: `source/Rules/Dungeon/DungeonRules.cs`
- Test: `source/Rules.Tests/Dungeon/ProgressionTests.cs`

**Interfaces:**
- Produces (behaviour of `Apply`): `use potion` heals 8 up to max HP and costs a turn; XP thresholds 10/25 raise level, +5 max HP and HP, +1 ATK; `descend` on `'>'` loads `Generator.Generate(seed, floor+1)`, moves the player to its start, resets `Seen`, keeps player stats, gold, kills and score, and monsters do not act that turn; killing the warden sets `BossDefeated` and +100 score; stepping on `'E'` with `BossDefeated` ⇒ `won` (without it: an ordinary floor tile, log "The way out is sealed while the Warden lives."); HP ≤ 0 after the monster phase ⇒ `lost`. `Score` is always `Gold + 10 × Kills + (BossDefeated ? 100 : 0)`.

- [ ] **Step 1: Write the failing tests:** `Potion_heals_8_capped_at_max`, `Level_up_at_10_and_25_xp`, `Descend_goes_to_floor_2_start_with_stats_kept`, `Descend_on_floor_2_reaches_floor_3_with_warden`, `Killing_warden_sets_BossDefeated_and_adds_100`, `Exit_without_boss_is_not_a_win`, `Exit_after_boss_is_won`, `Hp_zero_after_monster_phase_is_lost`, `Player_who_kills_last_monster_but_is_hit_to_zero_is_lost` *(Review Focus 3)*, `Score_formula_holds_after_every_action` (seed 5, 200 random-but-seeded legal actions).
- [ ] **Step 2: Run** `dotnet test source/Rules.Tests --filter ProgressionTests`. Expected: FAIL.
- [ ] **Step 3: Implement** the behaviours above in `Apply`.
- [ ] **Step 4: Run** all `Rules.Tests`. Expected: all pass.
- [ ] **Step 5: Commit** `"Rules: potions, levels, stairs, boss, win and lose"`.

### Task 6: Visibility, permitted actions and the browser view

**Files:**
- Create: `source/Rules/Dungeon/Visibility.cs`
- Modify: `source/Rules/Dungeon/DungeonRules.cs`, `MonsterTurns.cs` (use `CanSee`)
- Test: `source/Rules.Tests/Dungeon/ViewTests.cs`

**Interfaces:**
- Produces:
  - `static bool Visibility.CanSee(FloorMap map, Pos from, Pos to)`: Chebyshev distance ≤ 6 and a Bresenham line not blocked by `'#'` (end tiles excluded).
  - `static IReadOnlyList<string> Visibility.Visible(FloorMap map, Pos from)` and `Visibility.MergeSeen(IReadOnlyList<string> seen, IReadOnlyList<string> visible)`; `Apply`/`NewRun`/`descend` update `Seen`.
  - `static IReadOnlyList<DungeonAction> DungeonRules.PermittedActions(DungeonState s)`: empty unless `playing`; order: `use potion` (if potions > 0 and HP < max), `move` north/east/south/west (only those `Apply` would accept), `descend` (if on stairs), `wait`.
  - `static DungeonView DungeonRules.View(DungeonState s)`: `Rows` with never-seen tiles as `' '`; `Visible` = current field of view; monsters only if currently visible; items only on seen tiles; everything else copied.

- [ ] **Step 1: Write the failing tests:** `Walls_block_sight`, `Radius_is_6`, `Seen_tiles_stay_seen_after_moving_away`, `View_never_contains_an_unseen_monster_or_unseen_tile` (seeds 1–50: every monster in `View.Monsters` is visible; every `' '` in `Rows` is `'0'` in `Seen`), `Permitted_actions_order_and_contents` (art map with a potion in the bag, a wall north, stairs underfoot), `Permitted_actions_empty_when_complete`, `Every_permitted_action_is_accepted_by_Apply` (seeds 1–50 at turn 0 and after 20 actions).
- [ ] **Step 2: Run** `dotnet test source/Rules.Tests --filter ViewTests`. Expected: FAIL.
- [ ] **Step 3: Implement** `Visibility`, `PermittedActions`, `View`; switch monster sight to `CanSee`.
- [ ] **Step 4: Run** all `Rules.Tests`. Expected: all pass (re-check Task 4 chase test).
- [ ] **Step 5: Commit** `"Rules: field of view, permitted actions and the browser view"`.

### Task 7: Golden route for the reference seed

**Files:**
- Create: `source/Rules.Tests/Dungeon/AutoPlayer.cs`, `source/Rules.Tests/Dungeon/GoldenRouteTests.cs`, `source/fixtures/emberdeep-golden.json`

**Interfaces:**
- Produces: `fixtures/emberdeep-golden.json` = `{ "seed": int, "actions": DungeonAction[] (camelCase), "finalScore": int, "finalTurn": int, "finalFloor": 3, "status": "won" }`, consumed by Tasks 8 and 11.
- `AutoPlayer.Play(int seed, int maxTurns = 2000) -> (IReadOnlyList<DungeonAction> Actions, DungeonState Final)`: greedy, using only `View` + `PermittedActions` (what a player can know): drink if HP ≤ 40% and a potion is held; attack an adjacent visible monster; descend when on stairs; otherwise BFS on seen, walkable tiles to the nearest of: exit (if boss defeated), warden, stairs, unseen frontier; else `wait`.

- [ ] **Step 1: Write the tests:** `Golden_route_replays_to_a_win` (load the fixture, apply each action from `NewRun(seed)`; every action accepted; final status `won`, score/turn equal to the fixture) and `AutoPlayer_reproduces_the_golden_route` (same actions list). With env var `WRITE_GOLDEN=1`, a third test searches seeds 1..100 for the first one `AutoPlayer` wins and writes the fixture file into `source/fixtures/`.
- [ ] **Step 2: Run** with `WRITE_GOLDEN=1` once: `$env:WRITE_GOLDEN=1; dotnet test source/Rules.Tests --filter GoldenRouteTests; Remove-Item Env:WRITE_GOLDEN`. Expected: fixture written; note the seed, score and turns. If no seed in 1..100 wins, tune `Catalog` monster numbers (not the autoplayer), re-run Tasks 2–6 tests, then retry.
- [ ] **Step 3: Run** without the variable. Expected: both replay tests pass.
- [ ] **Step 4: Commit** `"Rules: recorded golden route for the reference seed"` (record seed/score in `project-plan.md` G1).

### Task 8: API: Emberdeep sessions, actions and storage

**Files:**
- Create: `source/Api/Dungeon/DungeonContracts.cs`, `DungeonStores.cs`, `DungeonRoutes.cs`
- Modify: `source/Api/Routes.cs` (dispatch only), `source/Api/Registrations.cs` (store registration), `source/Tests/Program.cs` (append owned block)

**Interfaces:**
- Consumes: `DungeonRules.NewRun/Apply/View/PermittedActions`, `Session`/`ISessionStore` (unchanged), `RequestParser`, `Routes.Error`, `TrainingFailures`, `SaveFailure`, `GameDb`, `SessionRow`, `SessionMapping.Json`.
- Produces:
  - `const string DungeonBoard.Id = "emberdeep"`.
  - `record DungeonSession(string SessionId, string BoardId, DungeonState State)`.
  - `record DungeonEnvelope(string SessionId, string BoardId, DungeonView View)` with `[JsonPropertyName("id")] string Id => SessionId`: **the only shape returned to callers** (never the full state).
  - `interface IDungeonStore { Task<DungeonSession?> LoadAsync(string id); Task SaveAsync(DungeonSession s, bool failAfterWrite = false); }`; `SqliteDungeonStore(GameDb)` uses the `Sessions` table, loads only rows with `BoardId == "emberdeep"`, saves inside a transaction and throws `SaveFailure` after the write when asked (same pattern as `SqliteStore`); `MemoryDungeonStore` (singleton dictionary).
  - `DungeonRoutes.Create(HttpContext, JsonElement body, IDungeonStore)`, `Get(string id, …)`, `Act(string id, …)`, `Hint(string id, …)` (Task 9).
  - Reason → HTTP: `WALL`/`EDGE`/`NO_ITEM`/`NOT_ON_STAIRS` → 409 `ILLEGAL_ACTION` (message `"Action rejected ({reason}); confirmed state is unchanged."`); `GAME_COMPLETE` → 409; body shape errors → 400 `INVALID_REQUEST` (checked before loading). Accepted → 200 `DungeonEnvelope`.
  - `POST /api/sessions { "boardId": "emberdeep", "seed"?: int }` → 201 + `Location`; seed absent ⇒ `Random.Shared.Next()`; seed present but not a JSON integer in `int` range ⇒ 400.
  - `Routes.Create`: if `boardId == "emberdeep"` call `DungeonRoutes.Create` (after the supplied body/`boardId` checks). `Get`/`Act`/`Hint`: first `IDungeonStore.LoadAsync(id)`; if found, delegate to `DungeonRoutes`; otherwise the supplied code runs unchanged.
  - Registrations: `memory`/`traced` ⇒ `MemoryDungeonStore` singleton as `IDungeonStore`; `sqlite` ⇒ `SqliteDungeonStore` scoped.

- [ ] **Step 1: Write the failing HTTP checks** in a `// >>> P5 owned: Emberdeep` block at the end of `Tests/Program.cs` (before any final summary), using `FixtureSupport.Check`, `ReadJsonAsync`, `GetSessionAsync` and the golden fixture:
  - create with the golden seed ⇒ 201; `view.floor == 1`, `view.status == "playing"`, `view.player.hp == 20`; GET equals the created envelope.
  - the first golden action ⇒ 200; GET equals the response.
  - the first `move` the golden route's start view shows as a wall ⇒ 409 `ILLEGAL_ACTION`, message contains `WALL`; GET unchanged.
  - `{` ⇒ 400; `{ "type": "jump" }` ⇒ 400; `{ "type": "use", "item": "sword" }` ⇒ 400; GET unchanged after each.
  - replay the rest of the golden route ⇒ last response `view.status == "won"`, `view.score == finalScore`; then `wait` ⇒ 409 `GAME_COMPLETE`; GET unchanged.
  - seeds `"abc"`, `1.5`, `9999999999` ⇒ 400; seed `-5` twice ⇒ two equal start views. *(Review Focus 5)*
  - `reference and emberdeep sessions coexist`: create one of each; GET of each returns its own shape (`state.movesRemaining` vs `view.floor`); East on the reference session still gives `movesRemaining 5`. *(Review Focus 1)*
  - with `TRAINING_FAILURES=1`: an Emberdeep action with `X-Training-Failure: after-write` ⇒ 500 `SAVE_FAILED`; GET unchanged.
- [ ] **Step 2: Run** `run.py test --source source --workspace runs\t8-red`. Expected: the supplied checks pass, the first Emberdeep check fails (`create returns 201` is 404 `Board not found`). Save the output line for the BEFORE column of G1.
- [ ] **Step 3: Implement** the contracts, stores, routes, dispatch and registrations above.
- [ ] **Step 4: Run** `run.py test --source source --workspace runs\t8-green`. Expected: exit 0, all supplied and Emberdeep checks `ok`.
- [ ] **Step 5: Commit** `"API: Emberdeep sessions, actions and storage on the existing Sessions table"`.

### Task 9: Dungeon hints

**Files:**
- Create: `source/hint-server/dungeon-advisor.mjs`
- Modify: `source/hint-server/server.mjs` (route `POST /api/hint/dungeon`), `source/Api/HintClient.cs` (new method), `source/Api/Dungeon/DungeonRoutes.cs` (`Hint`), `source/Tests/Program.cs` (owned block)

**Interfaces:**
- Produces:
  - `HintClient.AskDungeonAsync(DungeonView view, IReadOnlyList<DungeonAction> permitted, int stateVersion, string requestId) -> Task<JsonObject?>`: POST `/api/hint/dungeon` with `{ view, permitted, stateVersion }` (camelCase), same error handling as `AskAsync`.
  - `DungeonRoutes.Hint`: loads the stored session, sends `View(state)` + `PermittedActions(state)` + `stateVersion = state.Turn`; `null` reply ⇒ 503 `HINT_UNAVAILABLE`; otherwise returns the reply with `requestId`; **never saves**.
  - `dungeon-advisor.mjs`: `export async function adviseDungeon(view, permitted, mode, deadlineMs)` → `{ hint: { action, explanation } | null, source: "model" | "fallback" }`. Modes as the reference server: `success` (simulated strategy: drink if HP ≤ 50%; attack an adjacent visible monster, naming it; descend on stairs; else step that reduces distance to the exit/warden/stairs if seen, else the first permitted move), `validation` (`{ type: "move", direction: "up" }`), `timeout` (answers after 4 × deadline). Gate: the action matches one of `permitted` on `type`, `direction` and `item`, treating a missing field as `null` (the API serialises `DungeonAction` with explicit `null`s), and the explanation is 1–160 string units. Fallback: `use potion` if HP ≤ 30% of max and permitted; else the first permitted `move`; else `descend`; else `wait`; `null` if `permitted` is empty. Log line as the reference server (no view contents).

- [ ] **Step 1: Write the failing HTTP checks** (owned block): hint on a fresh golden-seed session ⇒ 200, `source == "model"` under the default `HINT_MODE=success`, `hint.action` is one of the start view's permitted actions; GET before == GET after *(no mutation)*; hint on a won session ⇒ 200 with `hint == null`.
- [ ] **Step 2: Run** `run.py test --source source --workspace runs\t9-red`. Expected: FAIL on the first hint check.
- [ ] **Step 3: Implement** the advisor, route, client method and API handler.
- [ ] **Step 4: Run** `run.py test` (new workspace), then `run.py rehearse --hint-mode validation` and `--hint-mode timeout` (new workspaces). Expected: exit 0 each (rehearse still exercises the reference board). Then `run.py serve --workspace runs\t9-serve --hint-mode validation` and one manual dungeon hint via `Invoke-RestMethod` ⇒ `source: "fallback"`.
- [ ] **Step 5: Commit** `"Hints: dungeon advisor with validation and fallback"`.

### Task 10: The game page

**Files:**
- Create: `source/Api/wwwroot/play/index.html`, `game.js`, `render.js`, `api.js`, `play.css`
- Modify: `source/Api/wwwroot/index.html` (one link "Play Emberdeep →" to `/play/`)

**Interfaces:**
- Consumes: the Task 8–9 routes and `DungeonEnvelope`/`DungeonView` JSON.
- Produces (DOM hooks used by Task 11): map container `#map` with one `.tile` per cell (`data-x`, `data-y`, classes `wall|floor|stairs|exit|unseen|visible`, glyph spans for `player|rat|goblin|warden|gold|potion|blade`); HUD `[data-field="floor|hp|maxHp|attack|defence|level|xp|gold|score|potions|turn|status"]`; `#log` (latest 8 lines); buttons `[data-action="north|east|south|west|wait|use|descend"]`, `#hint`, `#hint-text`, `#new-run`; `#busy` (visible while a request is in flight); `#session-id`; `#end-screen` with `#end-title` (`"You escaped Emberdeep!"` or `"You fell on floor N"`) and `#end-stats`; `#error` for API errors (shows `code` and `requestId`).
- Behaviour: on load, `?seed=N` ⇒ new run with that seed; otherwise continue `localStorage["emberdeep.sessionId"]` via GET (404 ⇒ new run). Keys: arrows/WASD move, Space wait, Q drink, `>` or Enter on stairs descend, H hint. **While `#busy` is visible, all input is ignored** *(Review Focus 2)*. After every response, render from the response only (no client-side rules). Status `won`/`lost` ⇒ show `#end-screen`, disable all action buttons and keys except `#new-run`. `#new-run` ⇒ POST a new session, store its ID; never deletes anything. 503 `HINT_UNAVAILABLE` ⇒ `#hint-text` "Hints are unavailable right now; keep playing." and the game stays usable. `render.js` exports pure `renderView(view, root)`; `api.js` wraps fetch and returns `{ status, body }`.

- [ ] **Step 1: Write the page** to the interface above (layout from spec 4.6: map left, HUD right, log below; dark stone colours; original glyphs or simple shapes).
- [ ] **Step 2: Run** `run.py serve --source source --workspace runs\t10-serve --hint-mode success`; open `http://127.0.0.1:5055/play/?seed=<golden seed>`. Check by hand: map and fog render; keys move; attacking shows log lines; potion pickup and drink; stairs to floor 2; hint text appears and nothing moves; reload continues the same run; `http://127.0.0.1:5055/` still shows the supplied page with the new link.
- [ ] **Step 3: Run** `run.py rehearse --source source --workspace runs\t10-rehearse --hint-mode success`. Expected: exit 0 (reference page untouched).
- [ ] **Step 4: Commit** `"Frontend: Emberdeep game page at /play/"`.

### Task 11: Browser acceptance tests (G1, G2)

**Files:**
- Create: `browser-tests/completed-run.mjs`, `browser-tests/reload-continue.mjs`, `browser-tests/README.md` (commands)

**Interfaces:**
- Consumes: Task 10 DOM hooks; `source/fixtures/emberdeep-golden.json`; Playwright imported from `process.env.W5_BROWSER_DIR` (`node_modules/playwright`), base URL from `argv[2]`. Exit code = number of failed checks, `ok`/`FAIL` lines like the supplied checker.

- [ ] **Step 1: Write `completed-run.mjs`:** open `/play/?seed=<golden seed>`; for each golden action press the matching key, waiting for `#busy` hidden; assert `#end-title` = `"You escaped Emberdeep!"`, `[data-field=score]` = `finalScore`, every `[data-action]` button disabled; then in the page `fetch` a `wait` action ⇒ 409 `GAME_COMPLETE`, and the GET envelope equals the one before. **Held key:** on a fresh seed, dispatch 5 `ArrowRight` keydowns without waiting; assert `turn` advanced by at most the number of completed responses and the GET equals the screen *(Review Focus 2)*.
- [ ] **Step 2: Write `reload-continue.mjs`:** fresh golden-seed run, 6 golden actions; record GET; reload; assert same `#session-id` and every HUD field equals the GET view; click `#new-run` ⇒ different session ID, floor 1, turn 0; GET of the old ID still returns the recorded envelope.
- [ ] **Step 3: Run against the pre-Task-10 commit** to keep the BEFORE evidence: `git stash`/checkout the Task 9 commit, `run.py serve` in a new workspace, then `$env:W5_BROWSER_DIR="$env:W5_PACKAGE\browser"; node browser-tests\completed-run.mjs http://127.0.0.1:5055`. Expected: FAIL (`/play/` 404). Save the output to `evidence/g1-before.log`. Return to the branch tip.
- [ ] **Step 4: Run both tests on the tip** (new serve workspace). Expected: exit 0; save `evidence/g1-after.log`, `evidence/g2-after.log`.
- [ ] **Step 5: Commit** `"Browser tests: completed run and reload/continue"`.

### Task 12: Review checkpoint and clean full run

**Files:**
- Create: `evidence/review-record.md`

- [ ] **Step 1:** `git diff --stat main` and read every changed file; record findings (location, concern, consequence, resolution) and a decision in `evidence/review-record.md`; fix essential findings with their own commits.
- [ ] **Step 2:** Fresh workspaces: `run.py test`, `rehearse --hint-mode success|validation|timeout`, `dotnet test source/Rules.Tests`, both browser tests. Expected: all exit 0; save logs to `evidence/`.
- [ ] **Step 3:** Three human usefulness judgements of dungeon hints (start, beside a monster, low HP) in `evidence/hint-judgements.md`, separate from the runtime gates.
- [ ] **Step 4: Commit** `"Review checkpoint: findings, fixes and full test run"`.

### Task 13: Restart, diagnosis and telemetry (acceptance 3 and 5)

- [ ] **Step 1: Restart:** `run.py serve --workspace runs\retained --hint-mode success`; play the golden seed to floor 2 in the browser; record GET; Ctrl+C; run the **same** command again; reload `/play/`. Expected: same session ID and an identical GET. Record that migration is explicit (`--migrate` in `migrate.log`) and that New run ≠ deleting `runs\retained\data\game.db`.
- [ ] **Step 2: Telemetry:** `run.py telemetry --source source --workspace runs\telemetry` (Loki/Grafana images via the BP mirror if needed). Take the `SAVE_FAILED` requestId; find it in `api.log`, `action-spans.jsonl` and `grafana-query.json`; explain it with the 500 response and the unchanged GET. Then repeat once by hand for an Emberdeep `SAVE_FAILED` (serve with `TRAINING_FAILURES=1`, send the header) and find its requestId in `api.log`.
- [ ] **Step 3:** Record both in `evidence/evidence-index.md` rows 3 and 5. **Commit** `"Evidence: restart and failure diagnosis"`.

### Task 14: Release and restore (acceptance 6)

- [ ] **Step 1:** `release.py init --workspace runs\release`; copy `source/` changes into `runs\release\source`; `git diff` there; commit; `pipeline` ⇒ candidate image; record `W5_GOOD` (Task 0) and `W5_CANDIDATE`.
- [ ] **Step 2:** `select --image $W5_CANDIDATE`, `sync`, `check`. Expected: `check` passes (reference flow) and `http://127.0.0.1:<port>/play/` plays Emberdeep. Record the label **LOCAL RECONCILE** (no classroom cluster).
- [ ] **Step 3: Restore:** `select --image $W5_GOOD`, `sync`, `check`; the database is kept. Then re-select the candidate and record the **final release choice** explicitly.
- [ ] **Step 4:** Fill evidence-index row 6. **Commit** `"Evidence: release, restore and final release choice"`.

### Task 15: Handover, evidence index and README

**Files:**
- Modify: `evidence/handover.md` (all 11 sections), `evidence/evidence-index.md` (rows 1–7, final release choice, revisit plan), `evidence/project-plan.md` (milestone log, contributions, help received)
- Create: `README.md` (project at a glance, screenshots from `/play/`, run/test commands, structure, evidence links, limitations), `screenshots/`

- [ ] **Step 1:** Write the handover from the real runs (commands with exits, sample responses, identities, retained-directory and reset semantics, restore commands, request-ID diagnosis, limitations: classroom cluster/Argo pending, peer replay pending, P4 not completed, simulated model only).
- [ ] **Step 2:** Screenshots: start of floor 1 (fog), a fight with the log, floor 3 boss, end screen, hint panel.
- [ ] **Step 3:** Demo rehearsal from the spec's demo row (playthrough, own diff and its BEFORE failure, rejected request → unchanged GET, authoritative hint state, image vs database recovery, own review decision).
- [ ] **Step 4: Commit** `"Handover, evidence index and README"`; merge `p5/emberdeep` into `main` with `--ff-only`.

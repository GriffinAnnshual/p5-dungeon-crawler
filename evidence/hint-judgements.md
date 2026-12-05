# Dungeon hint usefulness (human judgement)

The runtime gate only checks that a hint is **legal**: one of the actions the C# rules permit for the stored run,
with a 1-160 character explanation. Whether it is **helpful** is a separate human judgement, recorded here.

Recorded on 5 Dec 2026 against `runs/retained` (`run.py serve --hint-mode success`), golden seed 2, session
`41dafaacb0c247ee9912252a3ed1e80c` replayed along the golden route. Raw data: [`hint-cases.json`](hint-cases.json). In each case the GET
after the hint equalled the GET before it (the hint changed nothing).

| # | Situation (from the stored run) | Hint shown | Source, request ID | Legal (automatic) | Helpful? (my judgement) | Why |
|---|---|---|---|---|---|---|
| 1 | Start of the run, turn 0, 20/20 HP, nothing adjacent, stairs already seen | "Go south. Simulated model: head south towards the stairs." | model, `req-63021f9ed651` | Yes | | |
| 2 | Turn 16, 19/20 HP, a rat (4 HP) to the west | "Go west. Simulated model: attack the rat to the west (4 HP left)." | model, `req-6be26d094bbe` | Yes | | |
| 3 | Turn 38, 8/20 HP, 1 potion, a goblin with 1 HP left next to the player | "Drink a potion. Simulated model: drink a potion; you are at 8/20 HP." | model, `req-65508c5744f5` | Yes | | |

Fallback behaviour (validation and timeout modes) is checked separately in `hint-server/dungeon-advisor.test.mjs`
and in the `run.py rehearse --hint-mode validation|timeout` runs (`emberdeep hint: source is fallback`).

# Dungeon hint usefulness (human judgement)

The runtime gate only checks that a hint is **legal**: one of the actions the C# rules permit for the stored run, with a 1-160 character explanation. Whether it is **helpful** is a separate human judgement, recorded here.

Recorded on 5 Dec 2026 against `runs/review-serve` (`run.py serve --hint-mode success`), after the review fix that makes hints explore and collect before the stairs. Golden seed 2, session `6cd731fbb72c4a38a12dd0a581fd3ef1` replayed along the golden route. Raw data: `hint-cases.json`, collected with `helpers/collect_hint_cases.py`. In each case the GET after the hint equalled the GET before it (the hint changed nothing).

| # | Situation (from the stored run) | Hint shown | Source, request ID | Legal (automatic) | Helpful? (my judgement) | Why |
|---|---|---|---|---|---|---|
| 1 | Start of the run, turn 0, 20/20 HP, nothing adjacent; a rat, gold, a potion and the stairs already in view | "Go south. Simulated model: head south towards the rat." | model, `req-3fa84e3d5738` | Yes | Yes | Fighting the rat and picking up the gold and potion first earns experience, so you reach the Warden levelled up instead of rushing the stairs. |
| 2 | Turn 16, 19/20 HP, a rat (4 HP) to the west, a potion in view | "Go west. Simulated model: attack the rat to the west (4 HP left)." | model, `req-af58431e86bd` | Yes | Yes | The rat is next to you with 4 HP; attacking removes the threat before it keeps biting. |
| 3 | Turn 38, 8/20 HP, 1 potion, a goblin with 1 HP left next to the player | "Drink a potion. Simulated model: drink a potion; you are at 8/20 HP." | model, `req-839d1516838b` | Yes | Yes | At 8/20 HP, drinking is the safe choice. Attacking would kill the 1-HP goblin faster, so the hint is cautious rather than the best move. |

The **Helpful?** verdicts are my own human judgements (11 Dec 2026). I used Claude to help draft the explanations in **Why** based on those verdicts. I reviewed the wording against the recorded game situations; the tool did not make the helpfulness decisions.

Fallback behaviour (validation and timeout modes) is checked separately in `hint-server/dungeon-advisor.test.mjs` and in the `run.py rehearse --hint-mode validation|timeout` runs (`emberdeep hint: source is fallback`, logs in `full-run/`).

The first collection, before the review fix, hinted "head south towards the stairs" at the start of the run. That advice skipped the floor's monsters and items, which is what the fix changed.

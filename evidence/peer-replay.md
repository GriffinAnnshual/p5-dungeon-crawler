# Peer replay record (P5, manual step 7)

A peer from another team follows `evidence/handover.md` without help from the author. The author records where
they got stuck and fixes the handover.

| | |
|---|---|
| Peer | Rushwanth Balaji |
| Author | Griffin (learner-01) |
| Date | 11 Dec 2026 |
| Starting point (fresh copy of the repository, or the author's laptop) | Fresh copy / clean checkout (reported by Rushwanth) |
| Did the author help during the replay? (should be "no", or say where) | No (reported by Rushwanth) |

## Steps from the handover

Fill one row per step as it is tried. **Result:** worked / worked after a fix / could not do.

| # | Handover step | Result | Where it was unclear or failed (peer's words) | Time taken |
|---|---|---|---|---|
| 1 | Setup block: set `$env:W5_PACKAGE`, `$py`, `npm ci` | Worked | Nothing reported | 5 min |
| 2 | Section 4: start the game with `run.py serve`, open `/play/`, play a few turns | Worked | Nothing reported | 3 min |
| 3 | Section 4: run the rules tests and the hint tests | Worked | Nothing reported | 4 min |
| 4 | Section 4: run one browser test in a second window | Worked | Nothing reported | 3 min |
| 5 | Section 3: send a refused action (walk into a wall) and confirm the GET is unchanged | Worked | Nothing reported | 5 min |
| 6 | Section 7: reload and restart, and confirm the same run continues | Worked | Nothing reported | 4 min |
| 7 | Section 10: take the request ID from an error box and find it in `api.log` | Worked | Nothing reported | 3 min |
| 8 | Section 9: read the restore steps and say whether they could do them | Could follow independently (not executed) | Nothing reported | 3 min |

## Fixes made to the handover afterwards

| What the peer hit | Change made | Commit |
|---|---|---|
| Nothing reported as unclear | None needed | — |

Results recorded from Rushwanth's report; the replay was confirmed by the author on 11 Dec 2026.

## Peer's comment (optional)

Rushwanth: “There may be a few ways to make project setup and feature implementation easier.”


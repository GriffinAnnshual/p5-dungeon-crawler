# Emoji avatars for the map (approved 10 Dec 2026)

**Why.** The learner wants the map to look like a game, with pictures instead of letters.

**Approaches.**
- A: pixel-art SVG sprites drawn for the game.
- B: emoji. **Chosen by the learner.**
- C: a downloaded art pack. Ruled out: licence checks, and downloads need approval on a BP laptop.

**Design.**
- Mapping: player 🧙, rat 🐀, goblin 👺, Ember Warden 👹 (larger, glow kept), gold 💰, potion 🧪, blade 🗡️,
  stairs 🪜, exit 🚪.
- Walls and floor are unchanged.
- Only `wwwroot/play/render.js` (emoji map) and `play.css` (emoji font and sizing) change. Rules, API and
  storage stay the same.
- Hover titles and screen-reader names stay. Emoji are hidden from screen readers, so their names are read instead.

**Test.** `browser-tests/completed-run.mjs` checks that the player, the stairs and the Warden show their emoji.

**Not doing.** Custom art, animation, colour or rule changes.

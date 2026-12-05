// Review fix: Space and Enter on a focused button press that button (as in any web page) instead of being
// taken as the Wait / Take-the-stairs shortcuts, and the end screen moves focus to its New run button so a
// keyboard-only player can start again.
//   W5_BROWSER_DIR=<package>/browser node browser-tests/keyboard-access.mjs http://127.0.0.1:5055
import { check, finish, golden, loadPlaywright, openPage } from './support.mjs';

const base = process.argv[2] ?? 'http://127.0.0.1:5055';
const BUTTON = { north: 'north', east: 'east', south: 'south', west: 'west' };
const { chromium } = loadPlaywright();
const browser = await chromium.launch();
try {
  const p = await openPage(browser, base);
  const response = await p.page.goto(`${base}/play/?seed=${golden.seed}`);
  check(response?.status() === 200, `/play/ loads (HTTP ${response?.status()})`);
  if (response?.status() !== 200) finish('keyboard-access browser test');
  await p.ready();
  const id = await p.sessionId();

  // Space on the focused Hint button asks for a hint; it must not spend a turn waiting.
  await p.page.focus('#hint');
  await p.page.keyboard.press(' ');
  await p.page.waitForFunction(() => document.querySelector('#hint-text').textContent.length > 0, null, { timeout: 10_000 }).catch(() => {});
  await p.idle();
  check((await p.page.locator('#hint-text').innerText()).length > 0, 'Space on the focused Hint button shows a hint');
  check((await p.stored(id)).body.view.turn === 0, 'Space on the focused Hint button did not take a turn (stored turn 0)');
  await p.screenshot('06-hint-panel.png');

  // Enter on a focused move button makes that move; it must not be taken as "take the stairs".
  const first = golden.actions[0];
  await p.page.focus(`[data-action="${BUTTON[first.direction]}"]`);
  await p.page.keyboard.press('Enter');
  await p.page.waitForFunction(() => document.querySelector('[data-field="turn"]').textContent === '1', null, { timeout: 10_000 }).catch(() => {});
  await p.idle();
  check((await p.stored(id)).body.view.turn === 1, `Enter on the focused ${first.direction} button moves ${first.direction} (stored turn 1)`);
  check(await p.page.locator('#error').isHidden(), 'no error is shown after Enter on a move button');

  // Finish the run over the API, reload: the end screen takes focus, and Enter starts a new run.
  await p.page.evaluate(async ({ sid, actions }) => {
    for (const a of actions) await fetch(`/api/sessions/${sid}/actions`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(a) });
  }, { sid: id, actions: golden.actions.slice(1) });
  await p.page.reload();
  await p.ready();
  check(await p.page.locator('#end-screen').isVisible(), 'the finished run shows the end screen after reload');
  check(await p.page.evaluate(() => document.activeElement?.id) === 'end-new-run', 'focus is on the end screen New run button');
  await p.page.keyboard.press('Enter');
  await p.page.waitForFunction((old) => document.querySelector('#session-id').textContent !== old, id, { timeout: 10_000 }).catch(() => {});
  await p.idle();
  check((await p.sessionId()) !== id && (await p.field('turn')) === '0', 'Enter on New run starts a new run at turn 0');
  check(await p.page.locator('#end-screen').isHidden(), 'the end screen closes for the new run');
} finally {
  await browser.close();
}
finish('keyboard-access browser test');

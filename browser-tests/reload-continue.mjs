// G2 acceptance test: reload continues the same run; New run starts another and deletes nothing.
//   W5_BROWSER_DIR=<package>/browser node browser-tests/reload-continue.mjs http://127.0.0.1:5055
import { check, finish, golden, hudOf, loadPlaywright, openPage } from './support.mjs';

const base = process.argv[2] ?? 'http://127.0.0.1:5055';
const STEPS = 6;
const { chromium } = loadPlaywright();
const browser = await chromium.launch();
try {
  const p = await openPage(browser, base);
  const response = await p.page.goto(`${base}/play/?seed=${golden.seed}`);
  check(response?.status() === 200, `/play/ loads (HTTP ${response?.status()})`);
  if (response?.status() !== 200) finish('reload-continue browser test');
  await p.ready();
  for (const [i, action] of golden.actions.slice(0, STEPS).entries()) await p.play(action, i + 1);

  const id = await p.sessionId();
  const recorded = await p.stored(id);
  check(recorded.status === 200 && recorded.body.view.turn === STEPS, `after ${STEPS} actions the stored run is at turn ${STEPS}`);

  await p.page.reload();
  await p.ready();
  check((await p.sessionId()) === id, 'reload continues the same session ID');
  check(!p.page.url().includes('seed='), 'the address no longer starts a new seeded run on reload');
  const shown = await p.hud();
  const expected = hudOf(recorded.body.view);
  for (const name of Object.keys(expected)) check(shown[name] === expected[name], `after reload ${name} = ${shown[name]} (stored ${expected[name]})`);
  const tiles = await p.page.locator('#map .tile').evaluateAll((els) => els.map((t) => t.className.includes('unseen')));
  const unseen = recorded.body.view.rows.flatMap((row) => [...row].map((c) => c === ' '));
  check(JSON.stringify(tiles) === JSON.stringify(unseen), 'after reload the explored map is the same');

  await p.page.click('#new-run');
  await p.page.waitForFunction((old) => document.querySelector('#session-id').textContent !== old, id);
  await p.idle();
  const newId = await p.sessionId();
  check(newId !== id, 'New run creates a different session');
  check((await p.field('floor')) === '1' && (await p.field('turn')) === '0', 'the new run starts on floor 1 at turn 0');
  const old = await p.stored(id);
  check(old.status === 200 && JSON.stringify(old.body) === JSON.stringify(recorded.body), 'the old run is still stored, unchanged (New run deletes nothing)');

  await p.page.reload();
  await p.ready();
  check((await p.sessionId()) === newId, 'a reload now continues the new run');
} finally {
  await browser.close();
}
finish('reload-continue browser test');

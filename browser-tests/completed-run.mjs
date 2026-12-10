// G1 acceptance test: a completed Emberdeep run in a real browser.
//   W5_BROWSER_DIR=<package>/browser node browser-tests/completed-run.mjs http://127.0.0.1:5055
// Plays the golden route by keyboard on the reference seed, then checks the end screen, the disabled
// controls, that a further action is 409 GAME_COMPLETE with the stored run unchanged, and that a held
// key cannot send more than one action at a time.
import { check, finish, golden, loadPlaywright, openPage } from './support.mjs';

const base = process.argv[2] ?? 'http://127.0.0.1:5055';
const { chromium } = loadPlaywright();
const browser = await chromium.launch();
try {
  const p = await openPage(browser, base);
  const response = await p.page.goto(`${base}/play/?seed=${golden.seed}`);
  check(response?.status() === 200, `/play/ loads (HTTP ${response?.status()})`);
  if (response?.status() !== 200) finish('completed-run browser test');
  await p.ready();
  check((await p.field('floor')) === '1' && (await p.field('turn')) === '0', `seed ${golden.seed}: a new run starts on floor 1 at turn 0`);
  await p.screenshot('01-start-floor-1.png');
  check((await p.page.locator('#map .glyph.player').innerText()) === '🧙', 'the player is drawn as 🧙');
  const stairs = await p.page.locator('#map .tile.stairs').first().evaluate((t) => getComputedStyle(t, '::after').content).catch(() => 'none');
  check(stairs.includes('🪜'), `seen stairs are drawn as 🪜 (${stairs})`);

  let bossShot = false;
  for (const [i, action] of golden.actions.entries()) {
    await p.play(action, i + 1);
    if (i + 1 === 40) await p.screenshot('02-exploring.png');
    if (!bossShot && await p.page.locator('#map .glyph.warden').count() > 0) {
      await p.screenshot('03-ember-warden.png');
      check((await p.page.locator('#map .glyph.warden').innerText()) === '👹', 'the Ember Warden is drawn as 👹');
      bossShot = true;
    }
  }
  await p.screenshot('04-escaped.png');

  check(await p.page.locator('#end-screen').isVisible(), 'the end screen is shown');
  check((await p.page.locator('#end-title').innerText()) === 'You escaped Emberdeep!', 'end title: "You escaped Emberdeep!"');
  check((await p.field('score')) === String(golden.finalScore), `final score ${golden.finalScore} on screen`);
  check((await p.field('status')) === 'won' && (await p.field('floor')) === '3', 'status won on floor 3');
  const buttons = await p.page.locator('[data-action]').evaluateAll((els) => els.map((b) => b.disabled));
  check(buttons.length === 7 && buttons.every(Boolean), 'every action button is disabled');
  check(!(await p.page.locator('#new-run').isDisabled()), 'New run stays available');

  const id = await p.sessionId();
  const before = await p.stored(id);
  check(before.status === 200 && before.body.view.status === 'won', 'GET agrees: the stored run is won');
  await p.page.keyboard.press('ArrowRight');
  await p.idle();
  check((await p.field('turn')) === String(golden.finalTurn), 'a key press after the win changes nothing on screen');
  const late = await p.page.evaluate(async (sid) => {
    const r = await fetch(`/api/sessions/${sid}/actions`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: '{"type":"wait"}' });
    return { status: r.status, body: await r.json() };
  }, id);
  check(late.status === 409 && late.body.code === 'GAME_COMPLETE' && late.body.requestId, `wait after the win: 409 GAME_COMPLETE with request ${late.body.requestId}`);
  const after = await p.stored(id);
  check(JSON.stringify(after.body) === JSON.stringify(before.body), 'GET after the rejected action equals the GET before');

  // Review focus 2: five key presses with no waiting. Only one request may be in flight, so at most one
  // action is applied, and the screen must agree with the stored run afterwards.
  const q = await openPage(browser, base);
  const actionRequests = [];
  q.page.on('request', (r) => { if (r.method() === 'POST' && r.url().endsWith('/actions')) actionRequests.push(r.url()); });
  await q.page.goto(`${base}/play/?seed=7`);
  await q.ready();
  await q.page.evaluate(() => {
    for (let i = 0; i < 5; i++) document.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }));
  });
  await q.page.waitForTimeout(150);
  await q.idle();
  await q.page.waitForTimeout(150);
  check(actionRequests.length === 1, `held key: 5 presses sent ${actionRequests.length} action request(s)`);
  const held = await q.stored(await q.sessionId());
  check(Number(await q.field('turn')) <= 1 && (await q.field('turn')) === String(held.body.view.turn), `held key: screen turn ${await q.field('turn')} equals the stored turn`);
} finally {
  await browser.close();
}
finish('completed-run browser test');

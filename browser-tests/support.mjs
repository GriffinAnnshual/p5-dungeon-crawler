// Shared helpers for the Emberdeep browser tests. Playwright is the course's pinned copy
// (W5_BROWSER_DIR = the package's browser/ folder after `npm ci`), so nothing new is installed here.
import { createRequire } from 'node:module';
import { readFileSync, mkdirSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));

export function loadPlaywright() {
  const dir = process.env.W5_BROWSER_DIR;
  if (!dir) {
    console.error('Set W5_BROWSER_DIR to the Week 5 package browser folder (where npm ci installed Playwright).');
    process.exit(2);
  }
  return createRequire(join(dir, 'package.json'))('playwright');
}

export const golden = JSON.parse(readFileSync(join(here, '..', 'source', 'fixtures', 'emberdeep-golden.json'), 'utf8'));

const MOVE_KEY = { north: 'ArrowUp', east: 'ArrowRight', south: 'ArrowDown', west: 'ArrowLeft' };
export const keyFor = (a) => a.type === 'move' ? MOVE_KEY[a.direction] : { wait: ' ', use: 'q', descend: 'Enter' }[a.type];

let failures = 0;
export function check(condition, message) {
  console.log(`  ${condition ? 'ok  ' : 'FAIL'} ${message}`);
  if (!condition) failures += 1;
}
export function finish(name) {
  console.log(failures === 0 ? `PASS ${name}` : `FAIL ${name} (${failures})`);
  process.exit(failures);
}

/** Opens a page and returns small helpers bound to it. */
export async function openPage(browser, base) {
  const page = await browser.newPage({ viewport: { width: 1280, height: 900 } });
  const field = async (name) => (await page.locator(`[data-field="${name}"]`).first().innerText()).trim();
  const idle = () => page.waitForSelector('#busy', { state: 'hidden' });
  const ready = async () => {
    await page.waitForFunction(() => document.querySelector('#session-id')?.textContent.length > 0);
    await idle();
  };
  const sessionId = async () => (await page.locator('#session-id').innerText()).trim();
  const stored = (id) => page.evaluate(async (sid) => {
    const r = await fetch(`/api/sessions/${sid}`);
    return { status: r.status, body: await r.json() };
  }, id);
  const hud = async () => {
    const names = ['floor', 'hp', 'maxHp', 'attack', 'defence', 'level', 'xp', 'gold', 'score', 'potions', 'turn', 'status'];
    return Object.fromEntries(await Promise.all(names.map(async (n) => [n, await field(n)])));
  };
  /** Presses the key for one action and waits until the server's answer is on screen. */
  const play = async (action, expectedTurn) => {
    await page.keyboard.press(keyFor(action));
    await page.waitForFunction((t) => document.querySelector('[data-field="turn"]').textContent === String(t)
      && document.querySelector('#busy').hidden, expectedTurn, { timeout: 10_000 });
  };
  const screenshot = async (name) => {
    const dir = process.env.SCREENSHOT_DIR;
    if (!dir) return;
    mkdirSync(dir, { recursive: true });
    await page.screenshot({ path: join(dir, name), fullPage: true });
  };
  return { page, field, idle, ready, sessionId, stored, hud, play, screenshot };
}

/** The HUD values a view should produce (same names as the data-field hooks). */
export const hudOf = (view) => Object.fromEntries(Object.entries({
  floor: view.floor, hp: view.player.hp, maxHp: view.player.maxHp, attack: view.player.attack,
  defence: view.player.defence, level: view.player.level, xp: view.player.xp, gold: view.gold, score: view.score,
  potions: view.player.potions, turn: view.turn, status: view.status,
}).map(([k, v]) => [k, String(v)]));

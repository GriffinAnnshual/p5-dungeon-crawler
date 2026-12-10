import { check, finish, golden, loadPlaywright, openPage } from './support.mjs';

const base = process.argv[2] ?? 'http://127.0.0.1:5055';
const { chromium } = loadPlaywright();
const browser = await chromium.launch();
try {
  const p = await openPage(browser, base);
  await p.page.addInitScript(() => {
    window.__soundFrequencies = [];
    window.AudioContext = class {
      constructor() {
        this.currentTime = 0;
        this.destination = {};
      }
      resume() { return Promise.resolve(); }
      createOscillator() {
        const oscillator = {
          frequency: { setValueAtTime: (frequency) => { oscillator.frequencyValue = frequency; } },
          connect() {},
          start() { window.__soundFrequencies.push(oscillator.frequencyValue); },
          stop() {},
        };
        return oscillator;
      }
      createGain() {
        return {
          gain: { setValueAtTime() {}, exponentialRampToValueAtTime() {} },
          connect() {},
        };
      }
    };
  });
  const response = await p.page.goto(`${base}/play/?seed=${golden.seed}`);
  check(response?.status() === 200, `/play/ loads (HTTP ${response?.status()})`);
  if (response?.status() !== 200) finish('sound-effects browser test');
  await p.ready();

  check(await p.page.locator('#sound-toggle').getAttribute('aria-pressed') === 'false', 'sound is off by default');
  await p.play(golden.actions[0], 1);
  check(await p.page.evaluate(() => window.__soundFrequencies.length) === 0, 'gameplay is silent until sound is enabled');

  await p.page.click('#sound-toggle');
  await p.page.waitForFunction(() => document.querySelector('#sound-toggle').getAttribute('aria-pressed') === 'true');
  check(await p.page.locator('#sound-toggle').innerText() === 'Sound: on', 'sound toggle clearly reports that sound is on');
  await p.play(golden.actions[1], 2);
  check(await p.page.evaluate(() => window.__soundFrequencies.length > 0), 'an accepted action plays an original synthesized effect');

  const beforeHint = await p.page.evaluate(() => window.__soundFrequencies.length);
  await p.page.click('#hint');
  await p.page.waitForFunction(() => document.querySelector('#hint-text').textContent.length > 0);
  check(await p.page.evaluate((before) => window.__soundFrequencies.length > before, beforeHint), 'a hint plays its own effect');
} finally {
  await browser.close();
}
finish('sound-effects browser test');

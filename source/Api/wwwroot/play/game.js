// Emberdeep page: sends actions, shows whatever the server confirms. One request at a time: while
// #busy is shown every key and click is ignored, so a held key can never apply an action twice.
import { act, askHint, createRun, getRun } from './api.js';
import { renderView } from './render.js';
import { playEffect, setSoundEnabled } from './sound.js';

const STORAGE_KEY = 'emberdeep.sessionId';
const $ = (selector) => document.querySelector(selector);
const page = { sessionId: null, envelope: null, busy: false };

const KEYS = {
  ArrowUp: { type: 'move', direction: 'north' }, w: { type: 'move', direction: 'north' }, W: { type: 'move', direction: 'north' },
  ArrowRight: { type: 'move', direction: 'east' }, d: { type: 'move', direction: 'east' }, D: { type: 'move', direction: 'east' },
  ArrowDown: { type: 'move', direction: 'south' }, s: { type: 'move', direction: 'south' }, S: { type: 'move', direction: 'south' },
  ArrowLeft: { type: 'move', direction: 'west' }, a: { type: 'move', direction: 'west' }, A: { type: 'move', direction: 'west' },
  ' ': { type: 'wait' }, q: { type: 'use', item: 'potion' }, Q: { type: 'use', item: 'potion' },
  Enter: { type: 'descend' }, '>': { type: 'descend' },
};
const BUTTON_ACTION = {
  north: { type: 'move', direction: 'north' }, east: { type: 'move', direction: 'east' },
  south: { type: 'move', direction: 'south' }, west: { type: 'move', direction: 'west' },
  wait: { type: 'wait' }, use: { type: 'use', item: 'potion' }, descend: { type: 'descend' },
};

const same = (a, b) => a.type === b.type && (a.direction ?? null) === (b.direction ?? null) && (a.item ?? null) === (b.item ?? null);
const describe = (a) => a.type === 'move' ? `Go ${a.direction}` : a.type === 'use' ? 'Drink a potion' : a.type === 'descend' ? 'Take the stairs' : 'Wait a turn';

function setBusy(on) {
  page.busy = on;
  $('#busy').hidden = !on;
  document.body.toggleAttribute('data-busy', on);
}

function showError(text) {
  $('#error').textContent = text;
  $('#error').hidden = !text;
}

function errorText(res, what) {
  if (res.status === 0) return `Could not reach the game server, so nothing changed. Check it is running, then try ${what} again.`;
  const b = res.body ?? {};
  return `${b.code ?? `HTTP ${res.status}`}: ${b.message ?? 'Request failed.'} (request ${b.requestId ?? 'unknown'})`;
}

function clearSuggestion() {
  document.querySelectorAll('.suggested').forEach((el) => el.classList.remove('suggested'));
}

function show(envelope) {
  const before = page.envelope?.view;
  page.envelope = envelope;
  page.sessionId = envelope.sessionId;
  localStorage.setItem(STORAGE_KEY, envelope.sessionId);
  $('#session-id').textContent = envelope.sessionId;

  const view = envelope.view;
  renderView(view, document);

  if (before && before.floor === view.floor && view.player.hp < before.player.hp) {
    const frame = $('.map-frame');
    frame.classList.remove('hurt');
    void frame.offsetWidth; // restart the flash
    frame.classList.add('hurt');
  }

  const over = view.status !== 'playing';
  for (const button of document.querySelectorAll('[data-action]'))
    button.disabled = over || !envelope.permitted.some((p) => same(p, BUTTON_ACTION[button.dataset.action]));
  $('#hint').disabled = over;

  const wasOver = !$('#end-screen').hidden;
  $('#end-screen').hidden = !over;
  if (over && !wasOver) $('#end-new-run').focus(); // the action buttons just went disabled; give keyboard players a way on
  if (over) {
    $('#end-title').textContent = view.status === 'won' ? 'You escaped Emberdeep!' : `You fell on floor ${view.floor}`;
    const stats = [['Score', view.score], ['Floor', view.floor], ['Monsters defeated', view.kills], ['Gold', view.gold], ['Turns', view.turn]];
    $('#end-stats').replaceChildren(...stats.flatMap(([k, v]) => {
      const dt = document.createElement('dt'); dt.textContent = k;
      const dd = document.createElement('dd'); dd.textContent = String(v);
      return [dt, dd];
    }));
  }
}

async function guarded(work) {
  if (page.busy) return;
  setBusy(true);
  try { await work(); } finally { setBusy(false); }
}

function send(action) {
  return guarded(async () => {
    if (!page.sessionId || page.envelope?.view.status !== 'playing') return;
    const before = page.envelope.view;
    const res = await act(page.sessionId, action);
    if (res.status === 200) {
      showError('');
      clearSuggestion();
      $('#hint-text').textContent = '';
      playActionEffect(before, res.body.view);
      show(res.body);
    } else {
      showError(errorText(res, 'that move'));
      if (res.status === 409) playEffect('blocked');
    }
  });
}

function playActionEffect(before, after) {
  if (after.status === 'won') return playEffect('victory');
  if (after.status === 'lost') return playEffect('defeat');
  if (after.floor !== before.floor) return playEffect('stairs');
  if (after.player.hp < before.player.hp) return playEffect('hurt');
  if (after.player.hp > before.player.hp) return playEffect('heal');
  if (after.kills > before.kills || after.gold > before.gold
      || after.player.potions > before.player.potions
      || (!before.player.hasBlade && after.player.hasBlade)) return playEffect('pickup');
  playEffect('step');
}

function hint() {
  return guarded(async () => {
    if (!page.sessionId) return;
    const res = await askHint(page.sessionId);
    clearSuggestion();
    if (res.status === 200) {
      const h = res.body.hint;
      if (!h) { $('#hint-text').textContent = 'No hint: this run is over.'; return; }
      playEffect('hint');
      const from = res.body.source === 'model' ? 'Suggested' : 'Safe fallback';
      $('#hint-text').textContent = `${from}: ${describe(h.action)}. ${h.explanation}`;
      const target = Object.entries(BUTTON_ACTION).find(([, a]) => same(a, h.action));
      if (target) document.querySelector(`[data-action="${target[0]}"]`)?.classList.add('suggested');
    } else if (res.status === 503 || res.status === 0) {
      $('#hint-text').textContent = 'Hints are unavailable right now; keep playing.';
    } else {
      showError(errorText(res, 'the hint'));
    }
  });
}

function newRun(seed) {
  return guarded(async () => {
    const res = await createRun(seed);
    if (res.status !== 201) { showError(errorText(res, 'a new run')); return; }
    showError('');
    clearSuggestion();
    $('#hint-text').textContent = '';
    show(res.body);
    // Drop ?seed= so a reload continues this run instead of starting another one.
    if (location.search) history.replaceState(null, '', location.pathname);
  });
}

async function start() {
  const seedParam = new URLSearchParams(location.search).get('seed');
  if (seedParam !== null && /^-?\d+$/.test(seedParam)) return newRun(Number(seedParam));
  const saved = localStorage.getItem(STORAGE_KEY);
  if (saved) {
    let found = false;
    await guarded(async () => {
      const res = await getRun(saved);
      if (res.status === 200 && res.body?.boardId === 'emberdeep') { show(res.body); found = true; }
      else if (res.status === 0) showError(errorText(res, 'reloading the page'));
    });
    if (found || !$('#error').hidden) return;
  }
  return newRun();
}

document.addEventListener('keydown', (event) => {
  if (event.ctrlKey || event.metaKey || event.altKey) return;
  if (event.target instanceof HTMLElement && event.target.matches('input, textarea')) return;
  // Space and Enter on a focused button or link press that control, as anywhere on the web; the
  // Wait / Take-the-stairs shortcuts apply only when nothing pressable has focus.
  if ((event.key === ' ' || event.key === 'Enter') && event.target instanceof HTMLElement
      && event.target.closest('button, a, [role="button"]')) return;
  const isHint = event.key === 'h' || event.key === 'H';
  const action = KEYS[event.key];
  if (!action && !isHint) return;
  event.preventDefault();
  if (page.busy) return; // a held or repeated key is dropped while a request is in flight
  if (isHint) hint(); else send(action);
});

for (const button of document.querySelectorAll('[data-action]'))
  button.addEventListener('click', () => send(BUTTON_ACTION[button.dataset.action]));
$('#hint').addEventListener('click', hint);
$('#new-run').addEventListener('click', () => newRun());
$('#end-new-run').addEventListener('click', () => newRun());
$('#sound-toggle').addEventListener('click', async () => {
  const button = $('#sound-toggle');
  const requested = button.getAttribute('aria-pressed') !== 'true';
  try {
    const enabled = await setSoundEnabled(requested);
    if (!enabled) {
      showError('Sound effects are not supported by this browser.');
      return;
    }
    button.setAttribute('aria-pressed', String(requested));
    button.textContent = `Sound: ${requested ? 'on' : 'off'}`;
    button.setAttribute('aria-label', `${requested ? 'Disable' : 'Enable'} sound effects`);
    showError('');
  } catch (error) {
    await setSoundEnabled(false);
    showError(`Could not change sound settings: ${error.message}`);
  }
});

start();

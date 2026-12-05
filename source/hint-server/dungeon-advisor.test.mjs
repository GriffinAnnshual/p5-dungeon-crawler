// Tests for the dungeon advisor: node --test hint-server/
import test from 'node:test';
import assert from 'node:assert/strict';
import { adviseDungeon, fallbackAction, matchesPermitted } from './dungeon-advisor.mjs';

// The API sends DungeonAction with explicit nulls, so the fixtures do too.
const act = (type, extra = {}) => ({ type, direction: null, item: null, ...extra });
const move = (direction) => act('move', { direction });
const drink = act('use', { item: 'potion' });
const wait = act('wait');
const descend = act('descend');

const player = (over = {}) => ({ pos: { x: 2, y: 1 }, hp: 20, maxHp: 20, attack: 3, defence: 1, level: 1, xp: 0, potions: 0, hasBlade: false, ...over });
const view = (over = {}) => ({
  floor: 1, width: 7, height: 3,
  rows: ['#######', '#.....#', '#######'],
  visible: ['1111111', '1111111', '1111111'],
  player: player(), monsters: [], items: [], gold: 0, kills: 0, score: 0, turn: 0, bossDefeated: false,
  status: 'playing', log: [], ...over,
});
const goblin = (x, y) => ({ id: 'm1-1', kind: 'goblin', pos: { x, y }, hp: 7, maxHp: 7, attack: 3, defence: 1, xp: 5 });

test('success mode: the hint is permitted and comes from the model', async () => {
  const permitted = [move('east'), move('west'), wait];
  const result = await adviseDungeon(view(), permitted, 'success', 400);
  assert.equal(result.source, 'model');
  assert.ok(matchesPermitted(result.hint.action, permitted));
  assert.ok(result.hint.explanation.length >= 1 && result.hint.explanation.length <= 160);
});

test('success mode: attacks an adjacent visible monster and names it', async () => {
  const v = view({ monsters: [goblin(3, 1)] });
  const result = await adviseDungeon(v, [move('east'), move('west'), wait], 'success', 400);
  assert.deepEqual(result.hint.action, { type: 'move', direction: 'east' });
  assert.match(result.hint.explanation, /goblin/);
});

test('success mode: drinks at half health or below when a potion is permitted', async () => {
  const v = view({ player: player({ hp: 9, potions: 1 }) });
  const result = await adviseDungeon(v, [drink, move('east'), move('west'), wait], 'success', 400);
  assert.deepEqual(result.hint.action, { type: 'use', item: 'potion' });
});

test('success mode: takes the stairs when standing on them', async () => {
  const v = view({ rows: ['#######', '#.>...#', '#######'] });
  const result = await adviseDungeon(v, [move('east'), move('west'), descend, wait], 'success', 400);
  assert.deepEqual(result.hint.action, { type: 'descend' });
});

test('success mode: walks towards seen stairs', async () => {
  const v = view({ rows: ['#######', '#....>#', '#######'] });
  const result = await adviseDungeon(v, [move('east'), move('west'), wait], 'success', 400);
  assert.deepEqual(result.hint.action, { type: 'move', direction: 'east' });
  assert.match(result.hint.explanation, /stairs/);
});

test('validation mode: the impossible answer is replaced by the fallback', async () => {
  const permitted = [move('east'), move('west'), wait];
  const result = await adviseDungeon(view(), permitted, 'validation', 400);
  assert.equal(result.source, 'fallback');
  assert.deepEqual(result.hint.action, { type: 'move', direction: 'east' });
  assert.match(result.hint.explanation, /failed validation/);
});

test('timeout mode: a late answer is replaced by the fallback after the deadline', async () => {
  const started = Date.now();
  const result = await adviseDungeon(view(), [move('east'), wait], 'timeout', 50);
  assert.equal(result.source, 'fallback');
  assert.match(result.hint.explanation, /timed out/);
  assert.ok(Date.now() - started < 190, 'does not wait for the late answer');
});

test('fallback order: potion at 30% or below, else first move, else descend, else wait, else null', () => {
  const low = view({ player: player({ hp: 6, potions: 1 }) });
  assert.deepEqual(fallbackAction(low, [drink, move('south'), move('west'), descend, wait]), { type: 'use', item: 'potion' });
  const mid = view({ player: player({ hp: 7, potions: 1 }) });
  assert.deepEqual(fallbackAction(mid, [drink, move('south'), move('west'), wait]), { type: 'move', direction: 'south' });
  assert.deepEqual(fallbackAction(view(), [descend, wait]), { type: 'descend' });
  assert.deepEqual(fallbackAction(view(), [wait]), { type: 'wait' });
  assert.equal(fallbackAction(view(), []), null);
});

test('the gate treats a missing field as null', () => {
  assert.ok(matchesPermitted({ type: 'wait' }, [wait]));
  assert.ok(matchesPermitted({ type: 'move', direction: 'east' }, [move('east')]));
  assert.ok(!matchesPermitted({ type: 'move', direction: 'up' }, [move('east')]));
  assert.ok(!matchesPermitted({ type: 'use', item: 'sword' }, [drink]));
  assert.ok(!matchesPermitted(null, [wait]));
  assert.ok(!matchesPermitted('wait', [wait]));
});

test('a finished run gets no hint', async () => {
  const result = await adviseDungeon(view({ status: 'won' }), [], 'success', 400);
  assert.equal(result.hint, null);
});

test('the advisor never changes the view it was given', async () => {
  const v = view({ monsters: [goblin(3, 1)] });
  const before = JSON.stringify(v);
  await adviseDungeon(v, [move('east'), wait], 'success', 400);
  assert.equal(JSON.stringify(v), before);
});

// After review: rushing the stairs leaves a player under-levelled for the Ember Warden, so the simulated
// model explores and collects first, and takes the stairs once nothing else is known (the AutoPlayer order).
test('success mode: fetches a seen item before walking to seen stairs', async () => {
  const v = view({ rows: ['#######', '#.....#', '#######'], player: player({ pos: { x: 3, y: 1 } }),
    items: [{ id: 'i1-1', kind: 'gold', pos: { x: 1, y: 1 }, amount: 9 }] });
  const withStairs = { ...v, rows: ['#######', '#....>#', '#######'] };
  const result = await adviseDungeon(withStairs, [move('east'), move('west'), wait], 'success', 400);
  assert.deepEqual(result.hint.action, { type: 'move', direction: 'west' });
  assert.match(result.hint.explanation, /gold/);
});

test('success mode: explores unseen rooms before taking known stairs', async () => {
  const v = view({ rows: ['#######', ' ....>#', '#######'], player: player({ pos: { x: 3, y: 1 } }) });
  const result = await adviseDungeon(v, [move('east'), move('west'), wait], 'success', 400);
  assert.deepEqual(result.hint.action, { type: 'move', direction: 'west' });
  assert.match(result.hint.explanation, /unexplored/);
});

test('success mode: on the stairs with an item still in sight, fetch it first', async () => {
  const v = view({ rows: ['#######', '#.>...#', '#######'], items: [{ id: 'i1-2', kind: 'potion', pos: { x: 5, y: 1 }, amount: 0 }] });
  const result = await adviseDungeon(v, [move('east'), move('west'), descend, wait], 'success', 400);
  assert.deepEqual(result.hint.action, { type: 'move', direction: 'east' });
});

test('success mode: walks towards a visible monster that is not adjacent', async () => {
  const v = view({ monsters: [goblin(5, 1)] });
  const result = await adviseDungeon(v, [move('east'), move('west'), wait], 'success', 400);
  assert.deepEqual(result.hint.action, { type: 'move', direction: 'east' });
  assert.match(result.hint.explanation, /goblin/);
});

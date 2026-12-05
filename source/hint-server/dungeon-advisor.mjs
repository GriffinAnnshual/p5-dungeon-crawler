// Emberdeep advisor for the local hint server (P5).
//
// The .NET API sends the stored run's *view* (what the player can see) plus the permitted actions
// computed by the C# rules, so no dungeon rules are duplicated here. The "model" is a deterministic
// simulation selected by mode (success | validation | timeout); no live provider or key is used.
// Every answer passes a gate: the action must be one of the permitted actions and the explanation
// 1-160 string units. Otherwise a deterministic, safe fallback is used. Advice never changes state.

const ORDER = ['north', 'east', 'south', 'west'];
const STEP = { north: [0, -1], east: [1, 0], south: [0, 1], west: [-1, 0] };
const NAMES = { rat: 'rat', goblin: 'goblin', warden: 'Ember Warden' };
const MAX_EXPLANATION = 160;

const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
const compact = (a) => Object.fromEntries(Object.entries(a).filter(([, v]) => v !== null && v !== undefined));
const describe = (a) => a.type === 'move' ? `move ${a.direction}` : a.type === 'use' ? 'drink a potion' : a.type;

/** True when `action` equals one of `permitted` on type, direction and item (missing counts as null). */
export function matchesPermitted(action, permitted) {
  if (action === null || typeof action !== 'object') return false;
  const norm = (a) => [a.type ?? null, a.direction ?? null, a.item ?? null].join('|');
  return permitted.some((p) => norm(p) === norm(action));
}

/** Safe fallback: potion when HP is at 30% or below, else the first move (N, E, S, W), else descend, else wait. */
export function fallbackAction(view, permitted) {
  const find = (type) => permitted.find((a) => a.type === type);
  const low = view.player.hp * 10 <= view.player.maxHp * 3;
  const chosen = (low && find('use')) || find('move') || find('descend') || find('wait') || null;
  return chosen ? compact(chosen) : null;
}

/** Shortest walk over seen floor to the nearest tile matching `goal`: { direction, x, y }, or null. */
function firstStep(view, goal) {
  const { width, height, rows, player } = view;
  const start = player.pos;
  const key = (x, y) => y * width + x;
  const walkable = (x, y) => x >= 0 && y >= 0 && x < width && y < height && rows[y][x] !== ' ' && rows[y][x] !== '#';
  const first = new Map();
  const queue = [];
  for (const d of ORDER) {
    const [dx, dy] = STEP[d];
    const x = start.x + dx, y = start.y + dy;
    if (walkable(x, y) && !first.has(key(x, y))) { first.set(key(x, y), d); queue.push([x, y]); }
  }
  while (queue.length) {
    const [x, y] = queue.shift();
    if (goal(x, y)) return { direction: first.get(key(x, y)), x, y };
    for (const d of ORDER) {
      const [dx, dy] = STEP[d];
      const nx = x + dx, ny = y + dy;
      if (!walkable(nx, ny) || first.has(key(nx, ny)) || (nx === start.x && ny === start.y)) continue;
      first.set(key(nx, ny), first.get(key(x, y)));
      queue.push([nx, ny]);
    }
  }
  return null;
}

/** The simulated model's strategy for success mode. */
function strategy(view, permitted) {
  const has = (a) => matchesPermitted(a, permitted);
  const me = view.player;
  if (me.hp * 2 <= me.maxHp && has({ type: 'use', item: 'potion' }))
    return { action: { type: 'use', item: 'potion' }, explanation: `Simulated model: drink a potion; you are at ${me.hp}/${me.maxHp} HP.` };

  for (const d of ORDER) {
    const [dx, dy] = STEP[d];
    const m = view.monsters.find((x) => x.pos.x === me.pos.x + dx && x.pos.y === me.pos.y + dy);
    if (m && has({ type: 'move', direction: d }))
      return { action: { type: 'move', direction: d }, explanation: `Simulated model: attack the ${NAMES[m.kind] ?? m.kind} to the ${d} (${m.hp} HP left).` };
  }

  // Same order as the AutoPlayer that proves the balance: fight and collect before going down, because a
  // player who rushes the stairs reaches the Ember Warden under-levelled.
  const tile = (x, y) => view.rows[y][x];
  const at = (list, x, y) => list.find((o) => o.pos.x === x && o.pos.y === y);
  const goals = [];
  if (view.bossDefeated) goals.push([(x, y) => tile(x, y) === 'E', () => 'the exit']);
  goals.push([(x, y) => at(view.monsters, x, y), (x, y) => `the ${NAMES[at(view.monsters, x, y).kind] ?? 'monster'}`]);
  goals.push([(x, y) => at(view.items, x, y), (x, y) => `the ${at(view.items, x, y).kind}`]);
  goals.push([(x, y) => ORDER.some((d) => {
    const nx = x + STEP[d][0], ny = y + STEP[d][1];
    return nx >= 0 && ny >= 0 && nx < view.width && ny < view.height && tile(nx, ny) === ' ';
  }), () => 'unexplored rooms']);
  for (const [goal, name] of goals) {
    const step = firstStep(view, goal);
    if (step && has({ type: 'move', direction: step.direction }))
      return { action: { type: 'move', direction: step.direction }, explanation: `Simulated model: head ${step.direction} towards ${name(step.x, step.y)}.` };
  }
  if (has({ type: 'descend' }))
    return { action: { type: 'descend' }, explanation: `Simulated model: nothing left here; take the stairs down to floor ${view.floor + 1}.` };
  const stairs = firstStep(view, (x, y) => tile(x, y) === '>');
  if (stairs && has({ type: 'move', direction: stairs.direction }))
    return { action: { type: 'move', direction: stairs.direction }, explanation: `Simulated model: head ${stairs.direction} towards the stairs.` };
  return { action: { type: 'wait' }, explanation: 'Simulated model: wait and let the monsters come to you.' };
}

async function simulatedModel(view, permitted, mode, deadlineMs) {
  if (mode === 'timeout') {
    await sleep(deadlineMs * 4);
    return { action: permitted[0] ?? null, explanation: 'Late answer.' };
  }
  if (mode === 'validation') return { action: { type: 'move', direction: 'up' }, explanation: 'Simulated invalid answer.' };
  return strategy(view, permitted);
}

function valid(answer, permitted) {
  return answer !== null && typeof answer === 'object' && matchesPermitted(answer.action, permitted)
    && typeof answer.explanation === 'string' && answer.explanation.length > 0 && answer.explanation.length <= MAX_EXPLANATION;
}

/** -> { hint: { action, explanation } | null, source: "model" | "fallback" } */
export async function adviseDungeon(view, permitted, mode, deadlineMs) {
  if (view.status !== 'playing' || permitted.length === 0) return { hint: null, source: 'fallback' };
  let timer;
  const deadline = new Promise((resolve) => { timer = setTimeout(() => resolve('TIMEOUT'), deadlineMs); });
  const answer = await Promise.race([simulatedModel(view, permitted, mode, deadlineMs), deadline]);
  clearTimeout(timer);
  if (answer !== 'TIMEOUT' && valid(answer, permitted))
    return { hint: { action: compact(answer.action), explanation: answer.explanation }, source: 'model' };
  const why = answer === 'TIMEOUT' ? 'simulated model timed out' : 'simulated model answer failed validation';
  const action = fallbackAction(view, permitted);
  return {
    hint: action ? { action, explanation: `Fallback (${why}): ${describe(action)} is the first safe permitted action.` } : null,
    source: 'fallback',
  };
}

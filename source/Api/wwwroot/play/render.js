// Draws one DungeonView. Display only: every number and tile comes from the server's response, and
// nothing here decides what is legal (the rules live in C# on the server).

const TILE = { '#': 'wall', '.': 'floor', '>': 'stairs', 'E': 'exit', ' ': 'unseen' };
const GLYPH = { player: '🧙', rat: '🐀', goblin: '👺', warden: '👹', gold: '💰', potion: '🧪', blade: '🗡️' };
const NAME = { rat: 'Rat', goblin: 'Goblin', warden: 'Ember Warden', gold: 'Gold', potion: 'Potion', blade: 'Ember blade' };

function ensureGrid(map, width, height) {
  if (map.dataset.size === `${width}x${height}`) return;
  map.replaceChildren();
  map.style.setProperty('--cols', width);
  map.style.setProperty('--rows', height);
  for (let y = 0; y < height; y++) {
    for (let x = 0; x < width; x++) {
      const tile = document.createElement('div');
      tile.dataset.x = x;
      tile.dataset.y = y;
      map.append(tile);
    }
  }
  map.dataset.size = `${width}x${height}`;
}

function glyph(kind, title) {
  const span = document.createElement('span');
  span.className = `glyph ${kind}`;
  span.textContent = GLYPH[kind];
  span.title = title;
  span.setAttribute('aria-hidden', 'true'); // the map's label names what is in sight
  return span;
}

/** Renders the map, HUD fields and log of `view` into `root` (the page). */
export function renderView(view, root) {
  const map = root.querySelector('#map');
  ensureGrid(map, view.width, view.height);

  const things = new Map();
  for (const item of view.items) things.set(`${item.pos.x},${item.pos.y}`, glyph(item.kind, item.kind === 'gold' ? `${item.amount} gold` : NAME[item.kind]));
  for (const m of view.monsters) things.set(`${m.pos.x},${m.pos.y}`, glyph(m.kind, `${NAME[m.kind]}: ${m.hp} of ${m.maxHp} HP`));
  things.set(`${view.player.pos.x},${view.player.pos.y}`, glyph('player', 'You'));

  for (const tile of map.children) {
    const x = Number(tile.dataset.x), y = Number(tile.dataset.y);
    const kind = TILE[view.rows[y][x]] ?? 'floor';
    const lit = view.visible[y][x] === '1';
    tile.className = `tile ${kind}${lit ? ' visible' : ''}`;
    const thing = things.get(`${x},${y}`);
    if (thing) tile.replaceChildren(thing); else if (tile.firstChild) tile.replaceChildren();
  }
  map.setAttribute('aria-label', `Floor ${view.floor}. You are at column ${view.player.pos.x + 1}, row ${view.player.pos.y + 1}.`
    + (view.monsters.length ? ` In sight: ${view.monsters.map((m) => NAME[m.kind]).join(', ')}.` : ' No monsters in sight.'));

  const lantern = root.querySelector('#lantern');
  lantern.style.setProperty('--px', `${((view.player.pos.x + 0.5) / view.width) * 100}%`);
  lantern.style.setProperty('--py', `${((view.player.pos.y + 0.5) / view.height) * 100}%`);

  const p = view.player;
  const fields = {
    floor: view.floor, hp: p.hp, maxHp: p.maxHp, attack: p.attack, defence: p.defence, level: p.level, xp: p.xp,
    gold: view.gold, score: view.score, potions: p.potions, turn: view.turn, status: view.status,
  };
  for (const [name, value] of Object.entries(fields))
    for (const el of root.querySelectorAll(`[data-field="${name}"]`)) el.textContent = String(value);

  const bar = root.querySelector('#hp-bar');
  const share = p.maxHp ? p.hp / p.maxHp : 0;
  bar.style.width = `${Math.round(share * 100)}%`;
  bar.dataset.level = share <= 0.3 ? 'low' : share <= 0.6 ? 'mid' : 'high';
  root.querySelectorAll('.flasks i').forEach((flask, i) => flask.classList.toggle('full', i < p.potions));

  const log = root.querySelector('#log');
  log.replaceChildren(...view.log.map((line) => {
    const li = document.createElement('li');
    li.textContent = line;
    return li;
  }));
}

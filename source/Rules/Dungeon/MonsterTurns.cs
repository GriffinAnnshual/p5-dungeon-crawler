namespace Academy.Rules.Dungeon;

/// <summary>
/// The monsters' half of a turn. Monsters act in ID order: one next to the player attacks; otherwise a
/// goblin or the warden that can see the player steps closer (larger axis first), and a rat steps in a
/// random free direction. Monsters only ever stand on plain floor ('.'), never on each other.
/// </summary>
public static class MonsterTurns
{
    public static (Player Player, IReadOnlyList<Monster> Monsters, uint Rng, IReadOnlyList<string> Log) Run(
        FloorMap map, Player player, IReadOnlyList<Monster> monsters, int turn, uint rng)
    {
        var current = monsters.ToList();
        var log = new List<string>();
        foreach (var id in monsters.Select(m => m.Id).Order(StringComparer.Ordinal))
        {
            if (player.Hp <= 0) break;
            var index = current.FindIndex(m => m.Id == id);
            var monster = current[index];
            var name = Catalog.Stats(monster.Kind).Name;
            if (Distance(monster.Pos, player.Pos) == 1)
            {
                int damage;
                if (monster.Kind == "warden" && turn % Catalog.WardenHeavyEvery == 0)
                {
                    damage = Catalog.WardenHeavyDamage;
                    log.Add($"The {name} smashes you for {damage}!");
                }
                else
                {
                    var hit = Combat.Hit(monster.Attack, player.Defence, rng);
                    rng = hit.Rng;
                    damage = hit.Damage;
                    log.Add(hit.Critical ? $"The {name} hits you hard for {damage}!" : $"The {name} hits you for {damage}.");
                }
                player = player with { Hp = Math.Max(0, player.Hp - damage) };
                continue;
            }

            bool Free(Pos p) => p.X >= 0 && p.Y >= 0 && p.X < map.Width && p.Y < map.Height
                && map.Rows[p.Y][p.X] == '.' && p != player.Pos && current.All(m => m.Pos != p);

            Pos? step = null;
            if (monster.Kind == "rat")
            {
                var options = DungeonRules.DirectionOrder.Select(d => Offset(monster.Pos, d)).Where(Free).ToList();
                if (options.Count > 0)
                {
                    (var pick, rng) = Rng.Next(rng, options.Count);
                    step = options[pick];
                }
            }
            else if (Visibility.CanSee(map, monster.Pos, player.Pos))
            {
                var dx = Math.Sign(player.Pos.X - monster.Pos.X);
                var dy = Math.Sign(player.Pos.Y - monster.Pos.Y);
                var alongX = new Pos(monster.Pos.X + dx, monster.Pos.Y);
                var alongY = new Pos(monster.Pos.X, monster.Pos.Y + dy);
                var xFirst = Math.Abs(player.Pos.X - monster.Pos.X) >= Math.Abs(player.Pos.Y - monster.Pos.Y);
                var tries = (xFirst ? new[] { (dx, alongX), (dy, alongY) } : [(dy, alongY), (dx, alongX)])
                    .Where(t => t.Item1 != 0).Select(t => t.Item2);
                step = tries.Where(Free).Cast<Pos?>().FirstOrDefault();
            }
            if (step is { } to) current[index] = monster with { Pos = to };
        }
        return (player, current.ToArray(), rng, log);
    }

    internal static int Distance(Pos a, Pos b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

    internal static Pos Offset(Pos p, string direction)
    {
        var (dx, dy) = DungeonRules.Directions[direction];
        return new Pos(p.X + dx, p.Y + dy);
    }
}

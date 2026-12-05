using System.Text.Json;
using Academy.Rules.Dungeon;

namespace Academy.Rules.Tests.Dungeon;

/// <summary>
/// Builds a DungeonState from ASCII art so a test can say exactly what is where:
/// '@' player, '#' wall, '.' floor, '>' stairs, 'E' exit, 'r' rat, 'g' goblin, 'W' Ember Warden,
/// '$' gold (10), '!' potion, '/' Ember blade. Monster IDs m-1, m-2… (the warden is "warden"),
/// item IDs i-1, i-2…, in reading order. Every tile starts seen.
/// </summary>
public static class TestDungeons
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static DungeonState Build(string[] art, int floor = 1, Func<Player, Player>? player = null, int seed = 1)
    {
        var rows = new List<string>();
        var monsters = new List<Monster>();
        var items = new List<Item>();
        Pos? start = null;
        for (var y = 0; y < art.Length; y++)
        {
            var row = art[y].ToCharArray();
            for (var x = 0; x < row.Length; x++)
            {
                var pos = new Pos(x, y);
                var stats = row[x] switch { 'r' => Catalog.Rat, 'g' => Catalog.Goblin, 'W' => Catalog.Warden, _ => null };
                if (stats is not null)
                {
                    var id = stats.Kind == "warden" ? "warden" : $"m-{monsters.Count(m => m.Kind != "warden") + 1}";
                    monsters.Add(new Monster(id, stats.Kind, pos, stats.Hp, stats.Hp, stats.Attack, stats.Defence, stats.Xp));
                    row[x] = '.';
                }
                var item = row[x] switch { '$' => "gold", '!' => "potion", '/' => "blade", _ => null };
                if (item is not null)
                {
                    items.Add(new Item($"i-{items.Count + 1}", item, pos, item == "gold" ? 10 : 0));
                    row[x] = '.';
                }
                if (row[x] == '@')
                {
                    start = pos;
                    row[x] = '.';
                }
            }
            rows.Add(new string(row));
        }
        if (start is null) throw new ArgumentException("art needs an '@'");
        var p = new Player(start, Catalog.PlayerHp, Catalog.PlayerHp, Catalog.PlayerAttack, Catalog.PlayerDefence, 1, 0, 0, false);
        if (player is not null) p = player(p);
        var width = rows.Max(r => r.Length);
        var seen = rows.Select(r => new string('1', r.Length)).ToArray();
        return new DungeonState(seed, Rng.FromSeed(seed, 100), 0, new FloorMap(floor, width, rows.Count, rows.ToArray()), p,
            monsters.ToArray(), items.ToArray(), seen, 0, 0, 0, false, "playing", Array.Empty<string>());
    }

    public static string Snapshot(DungeonState state) => JsonSerializer.Serialize(state, Json);

    public static DungeonAction Move(string direction) => new("move", direction);
    public static readonly DungeonAction Wait = new("wait");
    public static readonly DungeonAction Drink = new("use", Item: "potion");
    public static readonly DungeonAction Descend = new("descend");
}

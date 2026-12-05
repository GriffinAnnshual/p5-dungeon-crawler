using System.Text.Json;
using Academy.Rules.Dungeon;
using Xunit;

namespace Academy.Rules.Tests.Dungeon;

/// <summary>Floor generation: same seed, same floor; always a connected, walled 21x15 map.</summary>
public class GeneratorTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static TheoryData<int, int> ManySeeds()
    {
        var data = new TheoryData<int, int>();
        for (var floor = 1; floor <= 3; floor++)
            foreach (var seed in Enumerable.Range(1, 200).Concat([0, -1, -77, int.MaxValue, int.MinValue]))
                data.Add(seed, floor);
        return data;
    }

    private static int Count(FloorMap map, char tile) => map.Rows.Sum(r => r.Count(c => c == tile));

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(99)]
    public void Same_seed_and_floor_give_identical_floors(int seed)
    {
        for (var floor = 1; floor <= 3; floor++)
            Assert.Equal(JsonSerializer.Serialize(Generator.Generate(seed, floor), Json),
                         JsonSerializer.Serialize(Generator.Generate(seed, floor), Json));
    }

    [Fact]
    public void Different_seeds_give_different_maps() =>
        Assert.NotEqual(Generator.Generate(1, 1).Map.Rows, Generator.Generate(2, 1).Map.Rows);

    [Fact]
    public void Different_floors_of_one_seed_differ() =>
        Assert.NotEqual(Generator.Generate(1, 1).Map.Rows, Generator.Generate(1, 2).Map.Rows);

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void Floor_outside_1_to_3_is_rejected(int floor) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Generator.Generate(1, floor));

    [Theory]
    [MemberData(nameof(ManySeeds))]
    public void Map_is_21_by_15_with_wall_border(int seed, int floor)
    {
        var map = Generator.Generate(seed, floor).Map;
        Assert.Equal(floor, map.Number);
        Assert.Equal((21, 15), (map.Width, map.Height));
        Assert.Equal(15, map.Rows.Count);
        Assert.All(map.Rows, r => Assert.Equal(21, r.Length));
        Assert.All(map.Rows, r => Assert.Matches("^[#.>E]+$", r));
        Assert.Equal(new string('#', 21), map.Rows[0]);
        Assert.Equal(new string('#', 21), map.Rows[14]);
        Assert.All(map.Rows, r => Assert.True(r[0] == '#' && r[20] == '#'));
    }

    [Theory]
    [MemberData(nameof(ManySeeds))]
    public void Every_floor_tile_is_reachable_from_start(int seed, int floor)
    {
        var g = Generator.Generate(seed, floor);
        var rows = g.Map.Rows;
        Assert.NotEqual('#', rows[g.Start.Y][g.Start.X]);
        var seen = new HashSet<(int, int)> { (g.Start.X, g.Start.Y) };
        var queue = new Queue<(int X, int Y)>([(g.Start.X, g.Start.Y)]);
        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            foreach (var (dx, dy) in new[] { (0, -1), (1, 0), (0, 1), (-1, 0) })
            {
                var (nx, ny) = (x + dx, y + dy);
                if (rows[ny][nx] != '#' && seen.Add((nx, ny))) queue.Enqueue((nx, ny));
            }
        }
        var open = 0;
        for (var y = 0; y < 15; y++) for (var x = 0; x < 21; x++) if (rows[y][x] != '#') open++;
        Assert.Equal(open, seen.Count);
    }

    [Theory]
    [MemberData(nameof(ManySeeds))]
    public void Floors_1_and_2_have_one_stairs_and_no_exit_Floor_3_has_one_exit_no_stairs_and_the_warden(int seed, int floor)
    {
        var g = Generator.Generate(seed, floor);
        if (floor < 3)
        {
            Assert.Equal(1, Count(g.Map, '>'));
            Assert.Equal(0, Count(g.Map, 'E'));
            Assert.DoesNotContain(g.Monsters, m => m.Kind == "warden");
        }
        else
        {
            Assert.Equal(0, Count(g.Map, '>'));
            Assert.Equal(1, Count(g.Map, 'E'));
            var warden = Assert.Single(g.Monsters, m => m.Kind == "warden");
            Assert.Equal("warden", warden.Id);
            Assert.Equal((30, 30, 4, 1), (warden.Hp, warden.MaxHp, warden.Attack, warden.Defence));
        }
    }

    [Theory]
    [InlineData(1, 3, 1, 3, 1, 0)]
    [InlineData(2, 2, 3, 3, 2, 1)]
    [InlineData(3, 0, 2, 2, 2, 0)]
    public void Counts_match_catalog(int floor, int rats, int goblins, int gold, int potions, int blades)
    {
        foreach (var seed in Enumerable.Range(1, 50))
        {
            var g = Generator.Generate(seed, floor);
            Assert.Equal(rats, g.Monsters.Count(m => m.Kind == "rat"));
            Assert.Equal(goblins, g.Monsters.Count(m => m.Kind == "goblin"));
            Assert.Equal(gold, g.Items.Count(i => i.Kind == "gold"));
            Assert.Equal(potions, g.Items.Count(i => i.Kind == "potion"));
            Assert.Equal(blades, g.Items.Count(i => i.Kind == "blade"));
            Assert.All(g.Monsters.Where(m => m.Kind == "rat"), m => Assert.Equal((4, 2, 0, 3), (m.Hp, m.Attack, m.Defence, m.Xp)));
            Assert.All(g.Monsters.Where(m => m.Kind == "goblin"), m => Assert.Equal((7, 3, 1, 5), (m.Hp, m.Attack, m.Defence, m.Xp)));
        }
    }

    [Theory]
    [MemberData(nameof(ManySeeds))]
    public void Nothing_spawns_on_start_stairs_exit_walls_or_another_entity_No_monster_in_the_first_room(int seed, int floor)
    {
        var g = Generator.Generate(seed, floor);
        var spots = g.Monsters.Select(m => m.Pos).Concat(g.Items.Select(i => i.Pos)).ToList();
        Assert.Equal(spots.Count, spots.Distinct().Count());
        Assert.DoesNotContain(g.Start, spots);
        Assert.All(spots, p => Assert.Equal('.', g.Map.Rows[p.Y][p.X]));
        var first = g.Rooms[0];
        Assert.True(first.Contains(g.Start));
        Assert.DoesNotContain(g.Monsters, m => first.Contains(m.Pos));
    }

    [Theory]
    [MemberData(nameof(ManySeeds))]
    public void Ids_are_unique_and_follow_the_pattern(int seed, int floor)
    {
        var g = Generator.Generate(seed, floor);
        var ids = g.Monsters.Select(m => m.Id).Concat(g.Items.Select(i => i.Id)).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.All(g.Monsters.Where(m => m.Kind != "warden"), m => Assert.StartsWith($"m{floor}-", m.Id));
        Assert.All(g.Items, i => Assert.StartsWith($"i{floor}-", i.Id));
    }

    [Fact]
    public void Gold_amounts_are_5_to_15()
    {
        var gold = Enumerable.Range(1, 200).SelectMany(s => Generator.Generate(s, 1).Items).Where(i => i.Kind == "gold").ToList();
        Assert.All(gold, i => Assert.InRange(i.Amount, 5, 15));
        Assert.Contains(gold, i => i.Amount == 5);
        Assert.Contains(gold, i => i.Amount == 15);
        Assert.All(Generator.Generate(1, 2).Items.Where(i => i.Kind != "gold"), i => Assert.Equal(0, i.Amount));
    }
}

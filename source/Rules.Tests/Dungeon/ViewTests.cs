using Academy.Rules.Dungeon;
using Xunit;
using static Academy.Rules.Tests.Dungeon.TestDungeons;

namespace Academy.Rules.Tests.Dungeon;

/// <summary>Fog of war, the list of permitted actions, and what the browser is allowed to see.</summary>
public class ViewTests
{
    private static FloorMap Map(params string[] rows) => new(1, rows[0].Length, rows.Length, rows);

    /// <summary>NewRun(seed) followed by up to n seeded random accepted actions.</summary>
    private static DungeonState Played(int seed, int n)
    {
        var s = DungeonRules.NewRun(seed);
        var choice = Rng.FromSeed(seed, 4242);
        for (var i = 0; i < n && s.Status == "playing"; i++)
        {
            var permitted = DungeonRules.PermittedActions(s);
            (var pick, choice) = Rng.Next(choice, permitted.Count);
            s = DungeonRules.Apply(s, permitted[pick]).State;
        }
        return s;
    }

    public static TheoryData<int, int> SeedsAndTurns()
    {
        var data = new TheoryData<int, int>();
        foreach (var seed in Enumerable.Range(1, 50)) { data.Add(seed, 0); data.Add(seed, 20); }
        return data;
    }

    [Fact]
    public void Walls_block_sight()
    {
        var map = Map("#########", "#...#...#", "#########");
        Assert.True(Visibility.CanSee(map, new Pos(1, 1), new Pos(3, 1)));
        Assert.True(Visibility.CanSee(map, new Pos(1, 1), new Pos(4, 1)), "the wall itself is visible");
        Assert.False(Visibility.CanSee(map, new Pos(1, 1), new Pos(5, 1)));
        Assert.False(Visibility.CanSee(map, new Pos(1, 1), new Pos(7, 1)));
    }

    [Fact]
    public void Radius_is_6()
    {
        var map = Map(new string('.', 15), new string('.', 15), new string('.', 15), new string('.', 15),
            new string('.', 15), new string('.', 15), new string('.', 15), new string('.', 15));
        Assert.True(Visibility.CanSee(map, new Pos(1, 1), new Pos(7, 1)));
        Assert.True(Visibility.CanSee(map, new Pos(1, 1), new Pos(7, 7)));
        Assert.False(Visibility.CanSee(map, new Pos(1, 1), new Pos(8, 1)));
        Assert.False(Visibility.CanSee(map, new Pos(1, 1), new Pos(1, 8)));
    }

    [Fact]
    public void Visible_marks_the_field_of_view()
    {
        var visible = Visibility.Visible(Map("#######", "#..#..#", "#######"), new Pos(1, 1));
        Assert.Equal("1111000", visible[1]);
        Assert.Equal("111", visible[0][..3]);
        Assert.Equal("00", visible[0][5..]);
        Assert.Equal("00", visible[2][5..]);
    }

    [Fact]
    public void MergeSeen_keeps_every_tile_ever_seen() =>
        Assert.Equal(["110", "011"], Visibility.MergeSeen(["100", "001"], ["010", "010"]));

    [Fact]
    public void NewRun_and_descend_start_with_the_start_room_seen()
    {
        var s = DungeonRules.NewRun(3);
        Assert.Equal('1', s.Seen[s.Player.Pos.Y][s.Player.Pos.X]);
        Assert.Equal(Visibility.Visible(s.Floor, s.Player.Pos), s.Seen);
    }

    [Fact]
    public void Seen_tiles_stay_seen_after_moving_away()
    {
        var s = DungeonRules.NewRun(3);
        var choice = Rng.FromSeed(3, 77);
        for (var i = 0; i < 60 && s.Status == "playing"; i++)
        {
            var permitted = DungeonRules.PermittedActions(s).Where(a => a.Type != "descend").ToList();
            (var pick, choice) = Rng.Next(choice, permitted.Count);
            var next = DungeonRules.Apply(s, permitted[pick]).State;
            for (var y = 0; y < s.Seen.Count; y++)
                for (var x = 0; x < s.Seen[y].Length; x++)
                    if (s.Seen[y][x] == '1') Assert.Equal('1', next.Seen[y][x]);
            Assert.Equal('1', next.Seen[next.Player.Pos.Y][next.Player.Pos.X]);
            s = next;
        }
    }

    [Theory]
    [MemberData(nameof(SeedsAndTurns))]
    public void View_never_contains_an_unseen_monster_or_unseen_tile(int seed, int turns)
    {
        var s = Played(seed, turns);
        var v = DungeonRules.View(s);
        Assert.Equal((s.Floor.Number, 21, 15), (v.Floor, v.Width, v.Height));
        Assert.Equal(Visibility.Visible(s.Floor, s.Player.Pos), v.Visible);
        for (var y = 0; y < 15; y++)
            for (var x = 0; x < 21; x++)
                Assert.Equal(s.Seen[y][x] == '1' ? s.Floor.Rows[y][x] : ' ', v.Rows[y][x]);
        Assert.All(v.Monsters, m => Assert.Equal('1', v.Visible[m.Pos.Y][m.Pos.X]));
        Assert.All(v.Items, i => Assert.Equal('1', s.Seen[i.Pos.Y][i.Pos.X]));
        Assert.Equal(s.Monsters.Count(m => v.Visible[m.Pos.Y][m.Pos.X] == '1'), v.Monsters.Count);
        Assert.Equal((s.Player, s.Gold, s.Score, s.Turn, s.Status), (v.Player, v.Gold, v.Score, v.Turn, v.Status));
    }

    [Fact]
    public void Permitted_actions_order_and_contents()
    {
        var s = Build(["#####", "#.#.#", "#.@.#", "#...#", "#####"], player: p => p with { Potions = 1, Hp = 12 });
        var rows = s.Floor.Rows.ToArray();
        rows[2] = "#.>.#";
        s = s with { Floor = s.Floor with { Rows = rows } };
        Assert.Equal(
            [Drink, Move("east"), Move("south"), Move("west"), Descend, Wait],
            DungeonRules.PermittedActions(s));
    }

    [Fact]
    public void No_potion_offered_at_full_hp_or_with_none()
    {
        var full = Build(["###", "#@#", "###"], player: p => p with { Potions = 2 });
        Assert.Equal([Wait], DungeonRules.PermittedActions(full));
        var none = Build(["###", "#@#", "###"], player: p => p with { Hp = 3 });
        Assert.Equal([Wait], DungeonRules.PermittedActions(none));
    }

    [Fact]
    public void Permitted_actions_empty_when_complete()
    {
        var s = Build(["#####", "#@..#", "#####"]);
        Assert.Empty(DungeonRules.PermittedActions(s with { Status = "won" }));
        Assert.Empty(DungeonRules.PermittedActions(s with { Status = "lost" }));
    }

    [Theory]
    [MemberData(nameof(SeedsAndTurns))]
    public void Every_permitted_action_is_accepted_by_Apply(int seed, int turns)
    {
        var s = Played(seed, turns);
        foreach (var a in DungeonRules.PermittedActions(s)) Assert.True(DungeonRules.Apply(s, a).Accepted, $"{a} rejected");
    }

    [Theory]
    [MemberData(nameof(SeedsAndTurns))]
    public void Every_accepted_action_is_permitted(int seed, int turns)
    {
        var s = Played(seed, turns);
        s = s with { Player = s.Player with { Potions = 1 } };
        DungeonAction[] all = [Move("north"), Move("east"), Move("south"), Move("west"), Wait, Drink, Descend];
        var permitted = DungeonRules.PermittedActions(s);
        foreach (var a in all.Where(a => DungeonRules.Apply(s, a).Accepted)) Assert.Contains(a, permitted);
    }

    [Fact]
    public void Goblin_behind_a_wall_does_not_chase()
    {
        var s = Build(["#########", "#@..#..g#", "#########"]);
        var after = DungeonRules.Apply(s, Wait).State;
        Assert.Equal(new Pos(7, 1), after.Monsters[0].Pos);
    }
}

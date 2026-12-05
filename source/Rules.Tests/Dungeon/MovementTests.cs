using Academy.Rules.Dungeon;
using Xunit;
using static Academy.Rules.Tests.Dungeon.TestDungeons;

namespace Academy.Rules.Tests.Dungeon;

/// <summary>New run, movement, pickups and every rejection reason.</summary>
public class MovementTests
{
    private static DungeonResult Accept(DungeonState s, DungeonAction a)
    {
        var r = DungeonRules.Apply(s, a);
        Assert.True(r.Accepted, $"expected accepted, got {r.Reason}");
        return r;
    }

    private static void AssertRejected(DungeonState s, DungeonAction? a, string reason)
    {
        var before = Snapshot(s);
        var r = DungeonRules.Apply(s, a);
        Assert.False(r.Accepted);
        Assert.Equal(reason, r.Reason);
        Assert.Equal(before, Snapshot(r.State));
    }

    [Fact]
    public void NewRun_starts_on_floor_1_with_catalog_stats()
    {
        var s = DungeonRules.NewRun(5);
        Assert.Equal((20, 20, 3, 1, 1, 0, 0, false), (s.Player.Hp, s.Player.MaxHp, s.Player.Attack, s.Player.Defence,
            s.Player.Level, s.Player.Xp, s.Player.Potions, s.Player.HasBlade));
        Assert.Equal(("playing", 0, 1, 5), (s.Status, s.Turn, s.Floor.Number, s.Seed));
        Assert.Equal((0, 0, 0, false), (s.Gold, s.Kills, s.Score, s.BossDefeated));
        Assert.Equal(Generator.Generate(5, 1).Start, s.Player.Pos);
        Assert.Equal(["You enter Emberdeep."], s.Log);
    }

    [Fact]
    public void NewRun_is_deterministic() =>
        Assert.Equal(Snapshot(DungeonRules.NewRun(11)), Snapshot(DungeonRules.NewRun(11)));

    [Fact]
    public void Move_onto_floor_moves_one_tile_and_counts_a_turn()
    {
        var r = Accept(Build(["#####", "#@..#", "#####"]), Move("east"));
        Assert.Equal(new Pos(2, 1), r.State.Player.Pos);
        Assert.Equal(1, r.State.Turn);
    }

    [Fact]
    public void Move_into_wall_is_rejected_WALL_and_state_unchanged() =>
        AssertRejected(Build(["#####", "#@..#", "#####"]), Move("north"), "WALL");

    [Fact]
    public void Move_off_map_is_rejected_EDGE() =>
        AssertRejected(Build(["@..", "...", "..."]), Move("west"), "EDGE");

    [Fact]
    public void Wait_is_accepted_and_counts_a_turn()
    {
        var r = Accept(Build(["#####", "#@..#", "#####"]), Wait);
        Assert.Equal(new Pos(1, 1), r.State.Player.Pos);
        Assert.Equal(1, r.State.Turn);
    }

    [Fact]
    public void Unknown_type_missing_direction_bad_item_and_null_are_INVALID_ACTION()
    {
        var s = Build(["#####", "#@..#", "#####"], player: p => p with { Potions = 1, Hp = 10 });
        AssertRejected(s, null, "INVALID_ACTION");
        AssertRejected(s, new DungeonAction(null), "INVALID_ACTION");
        AssertRejected(s, new DungeonAction("jump"), "INVALID_ACTION");
        AssertRejected(s, new DungeonAction("move"), "INVALID_ACTION");
        AssertRejected(s, new DungeonAction("move", "up"), "INVALID_ACTION");
        AssertRejected(s, new DungeonAction("move", "East"), "INVALID_ACTION");
        AssertRejected(s, new DungeonAction("use"), "INVALID_ACTION");
        AssertRejected(s, new DungeonAction("use", Item: "sword"), "INVALID_ACTION");
    }

    [Fact]
    public void Use_with_no_potions_is_NO_ITEM() =>
        AssertRejected(Build(["#####", "#@..#", "#####"], player: p => p with { Hp = 5 }), Drink, "NO_ITEM");

    [Fact]
    public void Descend_off_stairs_is_NOT_ON_STAIRS() =>
        AssertRejected(Build(["#####", "#@.>#", "#####"]), Descend, "NOT_ON_STAIRS");

    [Fact]
    public void Stepping_on_gold_adds_gold_and_score_and_removes_it()
    {
        var r = Accept(Build(["#####", "#@$.#", "#####"]), Move("east"));
        Assert.Equal((10, 10), (r.State.Gold, r.State.Score));
        Assert.Empty(r.State.Items);
        Assert.Contains("You pick up 10 gold.", r.State.Log);
    }

    [Fact]
    public void Stepping_on_potion_adds_one_up_to_3()
    {
        var r = Accept(Build(["#####", "#@!.#", "#####"]), Move("east"));
        Assert.Equal(1, r.State.Player.Potions);
        Assert.Empty(r.State.Items);

        var full = Accept(Build(["#####", "#@!.#", "#####"], player: p => p with { Potions = 3 }), Move("east"));
        Assert.Equal(3, full.State.Player.Potions);
        Assert.Single(full.State.Items);
        Assert.Contains("Your bag is full; the potion stays here.", full.State.Log);
    }

    [Fact]
    public void Stepping_on_blade_adds_2_attack_once()
    {
        var r = Accept(Build(["######", "#@//.#", "######"]), Move("east"));
        Assert.Equal((5, true), (r.State.Player.Attack, r.State.Player.HasBlade));
        var again = Accept(r.State, Move("east"));
        Assert.Equal(5, again.State.Player.Attack);
        Assert.Single(again.State.Items);
    }

    [Fact]
    public void Log_keeps_the_newest_8_lines()
    {
        var s = Build(["#####", "#@..#", "#####"]);
        for (var i = 0; i < 12; i++) s = Accept(s, Wait).State;
        Assert.Equal(8, s.Log.Count);
    }

    [Fact]
    public void Apply_never_mutates_its_input()
    {
        var s = Build(["#######", "#@$!/>#", "#######"], player: p => p with { Potions = 1, Hp = 10 });
        var before = Snapshot(s);
        foreach (var a in new[] { Move("east"), Move("north"), Wait, Drink, Descend, new DungeonAction("jump") })
        {
            DungeonRules.Apply(s, a);
            Assert.Equal(before, Snapshot(s));
        }
        var next = Accept(s, Move("east")).State;
        var nextBefore = Snapshot(next);
        Accept(next, Move("east"));
        Assert.Equal(nextBefore, Snapshot(next));
    }

    [Fact]
    public void Actions_after_won_or_lost_are_GAME_COMPLETE()
    {
        foreach (var status in new[] { "won", "lost" })
        {
            var s = Build(["#####", "#@..#", "#####"]) with { Status = status };
            AssertRejected(s, Move("east"), "GAME_COMPLETE");
            AssertRejected(s, Wait, "GAME_COMPLETE");
            AssertRejected(s, new DungeonAction("jump"), "GAME_COMPLETE");
        }
    }
}

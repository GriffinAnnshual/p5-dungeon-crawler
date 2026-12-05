using Academy.Rules.Dungeon;
using Xunit;
using static Academy.Rules.Tests.Dungeon.TestDungeons;

namespace Academy.Rules.Tests.Dungeon;

/// <summary>Potions, levelling up, the stairs, the boss, and how a run is won or lost.</summary>
public class ProgressionTests
{
    private static DungeonState Act(DungeonState s, DungeonAction a)
    {
        var r = DungeonRules.Apply(s, a);
        Assert.True(r.Accepted, r.Reason);
        return r.State;
    }

    private static DungeonState WithMonsterHp(DungeonState s, int hp) =>
        s with { Monsters = s.Monsters.Select(m => m with { Hp = hp }).ToArray() };

    /// <summary>Puts the stairs under the player (Build turns '@' into floor).</summary>
    private static DungeonState OnStairs(DungeonState s)
    {
        var rows = s.Floor.Rows.ToArray();
        var row = rows[s.Player.Pos.Y].ToCharArray();
        row[s.Player.Pos.X] = '>';
        rows[s.Player.Pos.Y] = new string(row);
        return s with { Floor = s.Floor with { Rows = rows } };
    }

    [Theory]
    [InlineData(10, 18)]
    [InlineData(17, 20)]
    public void Potion_heals_8_capped_at_max(int hp, int expected)
    {
        var s = Act(Build(["#####", "#@..#", "#####"], player: p => p with { Hp = hp, Potions = 2 }), Drink);
        Assert.Equal((expected, 1, 1), (s.Player.Hp, s.Player.Potions, s.Turn));
        Assert.Contains($"You drink a potion (+{expected - hp} HP).", s.Log);
    }

    [Fact]
    public void Drinking_at_full_hp_is_rejected_FULL_HP_and_keeps_the_potion()
    {
        var s = Build(["#####", "#@..#", "#####"], player: p => p with { Potions = 2 });
        var before = Snapshot(s);
        var r = DungeonRules.Apply(s, Drink);
        Assert.Equal((false, "FULL_HP"), (r.Accepted, r.Reason));
        Assert.Equal(before, Snapshot(r.State));
    }

    [Fact]
    public void Level_up_at_10_and_25_xp()
    {
        var s = Act(WithMonsterHp(Build(["#####", "#@r.#", "#####"], player: p => p with { Xp = 8 }), 1), Move("east"));
        Assert.Equal((2, 11, 25, 25, 4), (s.Player.Level, s.Player.Xp, s.Player.MaxHp, s.Player.Hp, s.Player.Attack));
        Assert.Contains("You reach level 2!", s.Log);

        s = Act(WithMonsterHp(Build(["#####", "#@r.#", "#####"], player: p => p with { Xp = 23, Level = 2, MaxHp = 25, Hp = 20, Attack = 4 }), 1), Move("east"));
        Assert.Equal((3, 26, 30, 25, 5), (s.Player.Level, s.Player.Xp, s.Player.MaxHp, s.Player.Hp, s.Player.Attack));
    }

    [Fact]
    public void No_level_beyond_3()
    {
        var s = Act(WithMonsterHp(Build(["#####", "#@r.#", "#####"], player: p => p with { Xp = 100, Level = 3, MaxHp = 30, Hp = 30, Attack = 5 }), 1), Move("east"));
        Assert.Equal((3, 30, 5), (s.Player.Level, s.Player.MaxHp, s.Player.Attack));
    }

    [Fact]
    public void Descend_goes_to_floor_2_start_with_stats_kept()
    {
        var start = OnStairs(Build(["#####", "#@..#", "#####"], seed: 9,
            player: p => p with { Hp = 13, Potions = 2, Xp = 12, Level = 2, Attack = 4, MaxHp = 25 })) with { Gold = 21, Kills = 3, Score = 51 };
        var s = Act(start, Descend);
        var floor2 = Generator.Generate(9, 2);
        Assert.Equal(2, s.Floor.Number);
        Assert.Equal(floor2.Map.Rows, s.Floor.Rows);
        Assert.Equal(floor2.Start, s.Player.Pos);
        Assert.Equal(start.Player with { Pos = floor2.Start }, s.Player);
        Assert.Equal((21, 3, 51, 1), (s.Gold, s.Kills, s.Score, s.Turn));
        // Monsters do not act on the turn you arrive.
        Assert.Equal(floor2.Monsters.Select(m => (m.Id, m.Pos, m.Hp)), s.Monsters.Select(m => (m.Id, m.Pos, m.Hp)));
        Assert.Equal(floor2.Items.Select(i => i.Id), s.Items.Select(i => i.Id));
        Assert.Equal(15, s.Seen.Count);
        Assert.Contains("You descend to floor 2.", s.Log);
    }

    [Fact]
    public void Descend_on_floor_2_reaches_floor_3_with_warden()
    {
        var s = Act(OnStairs(Build(["#####", "#@..#", "#####"], floor: 2, seed: 4)), Descend);
        Assert.Equal(3, s.Floor.Number);
        Assert.Single(s.Monsters, m => m.Kind == "warden");
        Assert.Contains(s.Floor.Rows, r => r.Contains('E'));
    }

    [Fact]
    public void Killing_warden_sets_BossDefeated_and_adds_100()
    {
        var s = Act(WithMonsterHp(Build(["#####", "#@W.#", "#####"], floor: 3), 1), Move("east"));
        Assert.True(s.BossDefeated);
        Assert.Equal((1, 110), (s.Kills, s.Score));
        Assert.Contains("The Ember Warden falls! The way out is open.", s.Log);
        Assert.Equal("playing", s.Status);
    }

    [Fact]
    public void Exit_without_boss_is_not_a_win()
    {
        var s = Act(Build(["#####", "#@E.#", "#####"], floor: 3), Move("east"));
        Assert.Equal(("playing", new Pos(2, 1)), (s.Status, s.Player.Pos));
        Assert.Contains("The way out is sealed while the Warden lives.", s.Log);
    }

    [Fact]
    public void Exit_after_boss_is_won()
    {
        var s = Act(Build(["#####", "#@E.#", "#####"], floor: 3) with { BossDefeated = true, Kills = 4, Gold = 30 }, Move("east"));
        Assert.Equal("won", s.Status);
        Assert.Equal(30 + 40 + 100, s.Score);
        Assert.Equal("You escaped Emberdeep!", s.Log[^1]);
    }

    [Fact]
    public void Hp_zero_after_monster_phase_is_lost()
    {
        var s = Act(Build(["####", "#@g#", "####"], player: p => p with { Hp = 1 }), Wait);
        Assert.Equal((0, "lost"), (s.Player.Hp, s.Status));
        Assert.Equal("You fall on floor 1.", s.Log[^1]);
        Assert.Equal("GAME_COMPLETE", DungeonRules.Apply(s, Wait).Reason);
    }

    [Fact]
    public void Player_who_kills_last_monster_but_is_hit_to_zero_is_lost()
    {
        var start = Build(["#####", "#@r.#", "#g..#", "#####"], player: p => p with { Hp = 1 });
        start = start with { Monsters = start.Monsters.Select(m => m.Kind == "rat" ? m with { Hp = 1 } : m).ToArray() };
        var s = Act(start, Move("east"));
        Assert.Equal((1, 10, "lost"), (s.Kills, s.Score, s.Status));
    }

    [Fact]
    public void Score_formula_holds_after_every_action()
    {
        var s = DungeonRules.NewRun(5);
        var choice = Rng.FromSeed(5, 999);
        DungeonAction[] all = [Move("north"), Move("east"), Move("south"), Move("west"), Wait, Drink, Descend];
        var accepted = 0;
        for (var i = 0; i < 2000 && accepted < 200 && s.Status == "playing"; i++)
        {
            (var pick, choice) = Rng.Next(choice, all.Length);
            var r = DungeonRules.Apply(s, all[pick]);
            if (!r.Accepted) continue;
            accepted++;
            s = r.State;
            Assert.Equal(s.Gold + 10 * s.Kills + (s.BossDefeated ? 100 : 0), s.Score);
            Assert.InRange(s.Player.Hp, 0, s.Player.MaxHp);
            Assert.Equal(s.Player.Hp == 0, s.Status == "lost");
        }
        Assert.True(accepted > 20);
    }
}

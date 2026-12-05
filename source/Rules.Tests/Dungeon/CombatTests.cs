using Academy.Rules.Dungeon;
using Xunit;
using static Academy.Rules.Tests.Dungeon.TestDungeons;

namespace Academy.Rules.Tests.Dungeon;

/// <summary>Bump-to-attack, damage, critical hits and what monsters do after every player action.</summary>
public class CombatTests
{
    /// <summary>The first RNG state (from seeds 0, 1, 2…) whose next roll is (or is not) a critical hit.</summary>
    private static uint StateWhere(bool critical)
    {
        for (var seed = 0; ; seed++)
        {
            var rng = Rng.FromSeed(seed, 0);
            if (Combat.Hit(3, 1, rng).Critical == critical) return rng;
        }
    }

    private static DungeonState Act(DungeonState s, DungeonAction a)
    {
        var r = DungeonRules.Apply(s, a);
        Assert.True(r.Accepted, r.Reason);
        return r.State;
    }

    [Theory]
    [InlineData(3, 1, 2)]
    [InlineData(5, 0, 5)]
    [InlineData(2, 2, 1)]
    [InlineData(1, 9, 1)]
    public void Hit_is_attack_minus_defence_minimum_1(int attack, int defence, int expected)
    {
        var rng = StateWhere(critical: false);
        var hit = Combat.Hit(attack, defence, rng);
        Assert.Equal((expected, false), (hit.Damage, hit.Critical));
        Assert.NotEqual(rng, hit.Rng);
    }

    [Fact]
    public void Critical_doubles_damage()
    {
        var hit = Combat.Hit(5, 1, StateWhere(critical: true));
        Assert.Equal((8, true), (hit.Damage, hit.Critical));
    }

    [Fact]
    public void Critical_hits_are_about_1_in_10()
    {
        var rng = Rng.FromSeed(3, 0);
        var crits = 0;
        for (var i = 0; i < 10_000; i++)
        {
            var hit = Combat.Hit(3, 1, rng);
            rng = hit.Rng;
            if (hit.Critical) crits++;
        }
        Assert.InRange(crits, 800, 1200);
    }

    [Fact]
    public void Moving_into_a_monster_attacks_and_does_not_move()
    {
        var s = Act(Build(["#####", "#@g.#", "#####"]), Move("east"));
        Assert.Equal(new Pos(1, 1), s.Player.Pos);
        var goblin = Assert.Single(s.Monsters);
        Assert.Contains(goblin.Hp, new[] { 7 - 2, 7 - 4 });
        Assert.Contains(s.Log, l => l.StartsWith("You hit the goblin") || l.StartsWith("You land a critical hit on the goblin"));
    }

    [Fact]
    public void Killing_a_monster_removes_it_adds_xp_kills_and_10_score()
    {
        var start = Build(["#####", "#@r.#", "#####"]);
        var s = Act(start with { Monsters = [start.Monsters[0] with { Hp = 1 }] }, Move("east"));
        Assert.Empty(s.Monsters);
        Assert.Equal((3, 1, 10), (s.Player.Xp, s.Kills, s.Score));
        Assert.Contains("The rat dies.", s.Log);
    }

    [Fact]
    public void Adjacent_monster_hits_the_player_after_the_players_action()
    {
        var s = Act(Build(["####", "#@g#", "####"]), Wait);
        Assert.Contains(s.Player.Hp, new[] { 20 - 2, 20 - 4 });
        Assert.Contains(s.Log, l => l.StartsWith("The goblin hits you"));
    }

    [Fact]
    public void Killed_monster_does_not_act_that_turn()
    {
        var start = Build(["####", "#@r#", "####"]);
        var s = Act(start with { Monsters = [start.Monsters[0] with { Hp = 1 }] }, Move("east"));
        Assert.Equal(20, s.Player.Hp);
    }

    [Fact]
    public void Goblin_chases_a_visible_player()
    {
        var s = Build(["########", "#@....g#", "#......#", "########"]);
        s = Act(s, Wait);
        Assert.Equal(new Pos(5, 1), s.Monsters[0].Pos);
        s = Act(s, Wait);
        Assert.Equal(new Pos(4, 1), s.Monsters[0].Pos);
    }

    [Fact]
    public void Goblin_steps_along_the_larger_axis_first()
    {
        var s = Act(Build(["########", "#@.....#", "#......#", "#.....g#", "########"]), Wait);
        Assert.Equal(new Pos(5, 3), s.Monsters[0].Pos);
    }

    [Fact]
    public void Rat_moves_randomly_but_deterministically()
    {
        var art = new[] { "#########", "#@......#", "#.......#", "#.......#", "#......r#", "#########" };
        List<Pos> Path()
        {
            var s = Build(art);
            var path = new List<Pos>();
            for (var i = 0; i < 10; i++)
            {
                s = Act(s, Wait);
                path.Add(s.Monsters[0].Pos);
            }
            return path;
        }
        var first = Path();
        Assert.Equal(first, Path());
        Assert.True(first.Distinct().Count() > 1, "the rat should wander");
    }

    [Fact]
    public void Monsters_never_enter_walls_stairs_exit_or_each_other()
    {
        var s = Build([
            "###########",
            "#@#.......#",
            "###.r.r...#",
            "#...r>E.r.#",
            "#..g......#",
            "###########",
        ], player: p => p with { Hp = 1000, MaxHp = 1000 });
        for (var turn = 0; turn < 300; turn++)
        {
            s = Act(s, Wait);
            Assert.All(s.Monsters, m => Assert.Equal('.', s.Floor.Rows[m.Pos.Y][m.Pos.X]));
            Assert.Equal(s.Monsters.Count, s.Monsters.Select(m => m.Pos).Distinct().Count());
            Assert.DoesNotContain(s.Monsters, m => m.Pos == s.Player.Pos);
        }
    }

    [Fact]
    public void Monsters_on_generated_floors_keep_to_floor_tiles()
    {
        foreach (var seed in Enumerable.Range(1, 30))
        {
            var s = DungeonRules.NewRun(seed);
            s = s with { Player = s.Player with { Hp = 10_000, MaxHp = 10_000 } };
            for (var turn = 0; turn < 60; turn++)
            {
                s = Act(s, Wait);
                Assert.All(s.Monsters, m => Assert.Equal('.', s.Floor.Rows[m.Pos.Y][m.Pos.X]));
                Assert.Equal(s.Monsters.Count, s.Monsters.Select(m => m.Pos).Distinct().Count());
            }
        }
    }

    [Fact]
    public void Warden_heavy_hit_every_third_turn()
    {
        var s = Build(["#####", "#@W.#", "#####"], floor: 3, player: p => p with { Hp = 200, MaxHp = 200 });
        for (var turn = 1; turn <= 6; turn++)
        {
            var hp = s.Player.Hp;
            s = Act(s, Wait);
            if (turn % 3 == 0)
            {
                Assert.Equal(hp - 8, s.Player.Hp);
                Assert.Equal("The Ember Warden smashes you for 8!", s.Log[^1]);
            }
            else
            {
                Assert.Contains(hp - s.Player.Hp, new[] { 3, 6 });
                Assert.StartsWith("The Ember Warden hits you", s.Log[^1]);
            }
        }
    }
}

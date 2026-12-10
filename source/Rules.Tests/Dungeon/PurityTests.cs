using Academy.Rules.Dungeon;
using Xunit;
using static Academy.Rules.Tests.Dungeon.TestDungeons;

namespace Academy.Rules.Tests.Dungeon;

/// <summary>
/// The rules are pure: Apply, PermittedActions and View never change the state they are given, whether the
/// action is accepted or refused. This fails if any rule edits the monster, item or seen arrays in place
/// instead of building new ones. The API depends on it: a refused action must leave the stored run unchanged.
/// </summary>
public class PurityTests
{
    private static readonly DungeonAction[] Every =
    [
        Move("north"), Move("east"), Move("south"), Move("west"), Wait, Drink, Descend,
        new("jump"), new("move", Direction: "up"), new("use", Item: "sword"), new(null),
    ];

    public static TheoryData<int, int> SeedsAndTurns()
    {
        var data = new TheoryData<int, int>();
        foreach (var seed in Enumerable.Range(1, 30)) { data.Add(seed, 0); data.Add(seed, 25); data.Add(seed, 120); }
        return data;
    }

    [Theory]
    [MemberData(nameof(SeedsAndTurns))]
    public void Apply_never_changes_the_state_it_is_given(int seed, int turns)
    {
        var s = DungeonRules.NewRun(seed);
        var choice = Rng.FromSeed(seed, 31337);
        for (var i = 0; i < turns && s.Status == "playing"; i++)
        {
            var permitted = DungeonRules.PermittedActions(s);
            (var pick, choice) = Rng.Next(choice, permitted.Count);
            s = DungeonRules.Apply(s, permitted[pick]).State;
        }
        s = s with { Player = s.Player with { Potions = 1 } }; // so Drink is tried as well

        var before = Snapshot(s);
        foreach (var action in Every)
        {
            DungeonRules.Apply(s, action);
            Assert.True(before == Snapshot(s), $"Apply({action}) changed its input state");
        }
        DungeonRules.PermittedActions(s);
        DungeonRules.View(s);
        Assert.Equal(before, Snapshot(s));
    }
}

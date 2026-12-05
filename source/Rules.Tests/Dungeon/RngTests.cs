using Academy.Rules.Dungeon;
using Xunit;

namespace Academy.Rules.Tests.Dungeon;

/// <summary>The seeded random numbers behind every dungeon: same seed, same numbers, always.</summary>
public class RngTests
{
    private static List<int> Draw(uint state, int count, int max)
    {
        var values = new List<int>();
        for (var i = 0; i < count; i++)
        {
            (var value, state) = Rng.Next(state, max);
            values.Add(value);
        }
        return values;
    }

    [Fact]
    public void Same_seed_gives_same_sequence() =>
        Assert.Equal(Draw(Rng.FromSeed(42, 1), 100, 1000), Draw(Rng.FromSeed(42, 1), 100, 1000));

    [Fact]
    public void Different_salts_give_different_sequences() =>
        Assert.NotEqual(Draw(Rng.FromSeed(42, 1), 10, 1000), Draw(Rng.FromSeed(42, 2), 10, 1000));

    [Fact]
    public void Values_are_in_range()
    {
        var values = Draw(Rng.FromSeed(7, 1), 10_000, 7);
        Assert.All(values, v => Assert.InRange(v, 0, 6));
        for (var v = 0; v < 7; v++) Assert.Contains(v, values);
    }

    [Fact]
    public void Zero_and_negative_seeds_work()
    {
        Assert.NotEqual(0u, Rng.FromSeed(0, 1));
        Assert.NotEqual(0u, Rng.FromSeed(-5, 1));
        Assert.Equal(Draw(Rng.FromSeed(0, 1), 20, 50), Draw(Rng.FromSeed(0, 1), 20, 50));
        Assert.Equal(Draw(Rng.FromSeed(-5, 1), 20, 50), Draw(Rng.FromSeed(-5, 1), 20, 50));
    }
}

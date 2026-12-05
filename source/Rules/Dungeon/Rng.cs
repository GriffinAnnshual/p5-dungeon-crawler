namespace Academy.Rules.Dungeon;

/// <summary>
/// Seeded xorshift32. The state is a plain number stored in DungeonState, so a saved run continues
/// with exactly the same "random" numbers after a reload or restart. No System.Random, no clock.
/// </summary>
public static class Rng
{
    private const uint ZeroReplacement = 0x9E3779B9;

    /// <summary>Start state for a seed; the salt separates streams (for example one per floor).</summary>
    public static uint FromSeed(int seed, int salt)
    {
        var x = unchecked((uint)seed * 2654435761u ^ (uint)salt * 40503u);
        x = Step(x == 0 ? ZeroReplacement : x);
        return x == 0 ? ZeroReplacement : x;
    }

    /// <summary>A value in 0..maxExclusive-1 and the next state.</summary>
    public static (int Value, uint State) Next(uint state, int maxExclusive)
    {
        if (maxExclusive <= 0) throw new ArgumentOutOfRangeException(nameof(maxExclusive));
        var next = Step(state == 0 ? ZeroReplacement : state);
        return ((int)(next % (uint)maxExclusive), next);
    }

    private static uint Step(uint x)
    {
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        return x;
    }
}

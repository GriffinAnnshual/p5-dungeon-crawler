namespace Academy.Rules.Dungeon;

public static class Combat
{
    /// <summary>Damage is attack minus defence, at least 1; a seeded 1-in-10 roll doubles it.</summary>
    public static (int Damage, bool Critical, uint Rng) Hit(int attack, int defence, uint rng)
    {
        var (roll, next) = Rng.Next(rng, Catalog.CritChance);
        var damage = Math.Max(1, attack - defence);
        var critical = roll == 0;
        return (critical ? damage * Catalog.CritMultiplier : damage, critical, next);
    }
}

namespace Academy.Rules.Dungeon;

/// <summary>Every tuning number in one place (design: docs/P5-PLAN.md sections 4.1-4.3).</summary>
public static class Catalog
{
    public const string BoardId = "emberdeep";

    public const int Width = 21;
    public const int Height = 15;
    public const int Floors = 3;
    public const int ViewRadius = 6;
    public const int LogLines = 8;

    public const int PlayerHp = 20;
    public const int PlayerAttack = 3;
    public const int PlayerDefence = 1;

    public const int PotionHeal = 8;
    public const int MaxPotions = 3;
    public const int BladeAttack = 2;
    public const int GoldMin = 5;
    public const int GoldMax = 15;

    /// <summary>XP needed for level 2 and level 3.</summary>
    public static readonly IReadOnlyList<int> LevelThresholds = [10, 25];
    public const int LevelHp = 5;
    public const int LevelAttack = 1;

    public const int KillScore = 10;
    public const int BossScore = 100;

    /// <summary>One chance in CritChance of a critical hit, which doubles the damage.</summary>
    public const int CritChance = 10;
    public const int CritMultiplier = 2;

    /// <summary>The boss's heavy hit lands on every turn number divisible by this.</summary>
    public const int WardenHeavyEvery = 3;
    public const int WardenHeavyDamage = 8;

    public sealed record MonsterStats(string Kind, string Name, int Hp, int Attack, int Defence, int Xp);

    public static readonly MonsterStats Rat = new("rat", "rat", 4, 2, 0, 3);
    public static readonly MonsterStats Goblin = new("goblin", "goblin", 7, 3, 1, 5);
    public static readonly MonsterStats Warden = new("warden", "Ember Warden", 30, 4, 1, 0);

    public static MonsterStats Stats(string kind) => kind switch
    {
        "rat" => Rat,
        "goblin" => Goblin,
        "warden" => Warden,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "unknown monster kind"),
    };

    /// <summary>What each floor holds (spec 4.3, floor 3 tuned in Task 7; the warden on floor 3 is extra).</summary>
    public sealed record FloorContents(int Rats, int Goblins, int Gold, int Potions, int Blades);

    public static FloorContents Contents(int floor) => floor switch
    {
        1 => new(Rats: 3, Goblins: 1, Gold: 3, Potions: 1, Blades: 0),
        2 => new(Rats: 2, Goblins: 3, Gold: 3, Potions: 2, Blades: 1),
        3 => new(Rats: 0, Goblins: 2, Gold: 2, Potions: 2, Blades: 0),
        _ => throw new ArgumentOutOfRangeException(nameof(floor)),
    };

    public static int Score(int gold, int kills, bool bossDefeated) =>
        gold + KillScore * kills + (bossDefeated ? BossScore : 0);
}

namespace Academy.Rules.Dungeon;

// Emberdeep records. Like the treasure rules, every function returns new values and never changes
// its inputs. External JSON is camelCase; C# properties stay PascalCase.

public sealed record Pos(int X, int Y);

/// <summary>One floor's tiles: '#' wall, '.' floor, '>' stairs down, 'E' exit (floor 3 only).</summary>
public sealed record FloorMap(int Number, int Width, int Height, IReadOnlyList<string> Rows);

/// <summary>Kind is rat, goblin or warden (the boss).</summary>
public sealed record Monster(string Id, string Kind, Pos Pos, int Hp, int MaxHp, int Attack, int Defence, int Xp);

/// <summary>Kind is gold, potion or blade. Amount is the gold value (0 for the others).</summary>
public sealed record Item(string Id, string Kind, Pos Pos, int Amount);

public sealed record Player(Pos Pos, int Hp, int MaxHp, int Attack, int Defence, int Level, int Xp, int Potions, bool HasBlade);

/// <summary>
/// Everything the server stores for one run. Rng is the random-number state carried from turn to
/// turn; Seen has one row of '0'/'1' per map row; Status is playing, won or lost; Log is newest last.
/// </summary>
public sealed record DungeonState(
    int Seed,
    uint Rng,
    int Turn,
    FloorMap Floor,
    Player Player,
    IReadOnlyList<Monster> Monsters,
    IReadOnlyList<Item> Items,
    IReadOnlyList<string> Seen,
    int Gold,
    int Kills,
    int Score,
    bool BossDefeated,
    string Status,
    IReadOnlyList<string> Log);

/// <summary>An action as received: any field may be missing or wrong. Type is move, wait, use or descend.</summary>
public sealed record DungeonAction(string? Type, string? Direction = null, string? Item = null);

/// <summary>Result of one action. A rejection carries a reason and the unchanged state.</summary>
public sealed record DungeonResult(bool Accepted, string? Reason, DungeonState State);

/// <summary>
/// What the browser may see: only tiles the player has seen (a space elsewhere), and only monsters and
/// items on tiles visible right now. Visible has one row of '0'/'1' per map row.
/// </summary>
public sealed record DungeonView(
    int Floor,
    int Width,
    int Height,
    IReadOnlyList<string> Rows,
    IReadOnlyList<string> Visible,
    Player Player,
    IReadOnlyList<Monster> Monsters,
    IReadOnlyList<Item> Items,
    int Gold,
    int Kills,
    int Score,
    int Turn,
    bool BossDefeated,
    string Status,
    IReadOnlyList<string> Log);

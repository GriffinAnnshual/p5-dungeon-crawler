namespace Academy.Rules.Dungeon;

/// <summary>Field of view.</summary>
public static class Visibility
{
    public static bool CanSee(FloorMap map, Pos from, Pos to) =>
        Math.Max(Math.Abs(from.X - to.X), Math.Abs(from.Y - to.Y)) <= Catalog.ViewRadius;
}

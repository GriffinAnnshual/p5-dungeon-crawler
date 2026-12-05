namespace Academy.Rules.Dungeon;

/// <summary>
/// Field of view: a tile is visible when it is within 6 tiles (in both directions) and the straight
/// line to it (Bresenham) does not pass through a wall. The wall itself can be seen.
/// </summary>
public static class Visibility
{
    public static bool CanSee(FloorMap map, Pos from, Pos to)
    {
        if (Math.Max(Math.Abs(from.X - to.X), Math.Abs(from.Y - to.Y)) > Catalog.ViewRadius) return false;
        int x = from.X, y = from.Y;
        int dx = Math.Abs(to.X - x), dy = -Math.Abs(to.Y - y);
        int sx = Math.Sign(to.X - x), sy = Math.Sign(to.Y - y);
        var err = dx + dy;
        while (true)
        {
            var e2 = 2 * err;
            if (e2 >= dy) { err += dy; x += sx; }
            if (e2 <= dx) { err += dx; y += sy; }
            if (x == to.X && y == to.Y) return true;
            if (map.Rows[y][x] == '#') return false;
        }
    }

    /// <summary>One row of '0'/'1' per map row: what can be seen from `from` right now.</summary>
    public static IReadOnlyList<string> Visible(FloorMap map, Pos from)
    {
        var rows = new string[map.Height];
        for (var y = 0; y < map.Height; y++)
        {
            var row = new char[map.Width];
            for (var x = 0; x < map.Width; x++)
                row[x] = (x == from.X && y == from.Y) || CanSee(map, from, new Pos(x, y)) ? '1' : '0';
            rows[y] = new string(row);
        }
        return rows;
    }

    public static IReadOnlyList<string> MergeSeen(IReadOnlyList<string> seen, IReadOnlyList<string> visible) =>
        seen.Zip(visible, (s, v) => new string(s.Zip(v, (a, b) => a == '1' || b == '1' ? '1' : '0').ToArray())).ToArray();
}

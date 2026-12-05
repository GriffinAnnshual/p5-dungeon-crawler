using System.Text;

namespace Academy.Rules.Dungeon;

/// <summary>A rectangular room: X, Y is its top-left floor tile.</summary>
public sealed record Room(int X, int Y, int W, int H)
{
    public Pos Centre => new(X + W / 2, Y + H / 2);
    public bool Contains(Pos p) => p.X >= X && p.X < X + W && p.Y >= Y && p.Y < Y + H;
    public IEnumerable<Pos> Tiles()
    {
        for (var y = Y; y < Y + H; y++)
            for (var x = X; x < X + W; x++)
                yield return new Pos(x, y);
    }
}

public sealed record GeneratedFloor(FloorMap Map, Pos Start, IReadOnlyList<Monster> Monsters, IReadOnlyList<Item> Items, IReadOnlyList<Room> Rooms);

/// <summary>
/// Builds one floor from (seed, floor number): 4-6 rooms joined in order by L-shaped corridors.
/// The player starts in room 0; the last room holds the stairs (floors 1-2) or the Ember Warden and the
/// exit (floor 3). Monsters never start in room 0. Pure: the same inputs always give the same floor.
/// </summary>
public static class Generator
{
    private const int MaxAttempts = 2000;

    public static GeneratedFloor Generate(int seed, int floorNumber)
    {
        if (floorNumber < 1 || floorNumber > Catalog.Floors) throw new ArgumentOutOfRangeException(nameof(floorNumber));
        var rng = Rng.FromSeed(seed, floorNumber);
        int Roll(int max) { (var v, rng) = Rng.Next(rng, max); return v; }

        var grid = new char[Catalog.Height][];
        for (var y = 0; y < Catalog.Height; y++) grid[y] = Enumerable.Repeat('#', Catalog.Width).ToArray();

        // Rooms: random rectangles inside the border, at least one wall tile apart.
        var target = 4 + Roll(3);
        var rooms = new List<Room>();
        for (var attempt = 0; attempt < MaxAttempts && rooms.Count < target; attempt++)
        {
            var w = 3 + Roll(4);
            var h = 3 + Roll(3);
            var room = new Room(1 + Roll(Catalog.Width - 1 - w), 1 + Roll(Catalog.Height - 1 - h), w, h);
            if (rooms.All(r => room.X + room.W < r.X || r.X + r.W < room.X || room.Y + room.H < r.Y || r.Y + r.H < room.Y))
                rooms.Add(room);
        }
        if (rooms.Count < 3) throw new InvalidOperationException($"seed {seed} floor {floorNumber}: only {rooms.Count} rooms fit");

        foreach (var room in rooms)
            foreach (var p in room.Tiles()) grid[p.Y][p.X] = '.';

        // Corridors: room i to room i+1, horizontal-then-vertical or the other way round.
        for (var i = 0; i + 1 < rooms.Count; i++)
        {
            var (a, b) = (rooms[i].Centre, rooms[i + 1].Centre);
            var corner = Roll(2) == 0 ? new Pos(b.X, a.Y) : new Pos(a.X, b.Y);
            Carve(grid, a, corner);
            Carve(grid, corner, b);
        }

        var start = rooms[0].Centre;
        var last = rooms[^1];
        var monsters = new List<Monster>();
        var taken = new HashSet<Pos> { start };
        if (floorNumber < Catalog.Floors)
        {
            grid[last.Centre.Y][last.Centre.X] = '>';
        }
        else
        {
            // Exit: the corner of the boss room farthest from the start, one tile inside its walls.
            var corners = new[]
            {
                new Pos(last.X, last.Y), new Pos(last.X + last.W - 1, last.Y),
                new Pos(last.X, last.Y + last.H - 1), new Pos(last.X + last.W - 1, last.Y + last.H - 1),
            };
            var exit = corners.OrderByDescending(c => Math.Abs(c.X - start.X) + Math.Abs(c.Y - start.Y)).First();
            grid[exit.Y][exit.X] = 'E';
            monsters.Add(Spawn("warden", Catalog.Warden, last.Centre));
            taken.Add(last.Centre);
        }

        // Free tiles, in a fixed order so the same RNG draws always pick the same tiles.
        List<Pos> Free(IEnumerable<Room> from) => from.SelectMany(r => r.Tiles()).Distinct()
            .Where(p => grid[p.Y][p.X] == '.' && !taken.Contains(p)).ToList();
        Pos Take(IEnumerable<Room> from)
        {
            var free = Free(from);
            if (free.Count == 0) throw new InvalidOperationException($"seed {seed} floor {floorNumber}: no free tile");
            var p = free[Roll(free.Count)];
            taken.Add(p);
            return p;
        }

        var contents = Catalog.Contents(floorNumber);
        var monsterRooms = rooms.Skip(1).ToList();
        var n = 0;
        for (var i = 0; i < contents.Rats; i++) monsters.Add(Spawn($"m{floorNumber}-{++n}", Catalog.Rat, Take(monsterRooms)));
        for (var i = 0; i < contents.Goblins; i++) monsters.Add(Spawn($"m{floorNumber}-{++n}", Catalog.Goblin, Take(monsterRooms)));

        var items = new List<Item>();
        var k = 0;
        for (var i = 0; i < contents.Gold; i++)
        {
            var pos = Take(rooms);
            items.Add(new Item($"i{floorNumber}-{++k}", "gold", pos, Catalog.GoldMin + Roll(Catalog.GoldMax - Catalog.GoldMin + 1)));
        }
        for (var i = 0; i < contents.Potions; i++) items.Add(new Item($"i{floorNumber}-{++k}", "potion", Take(rooms), 0));
        for (var i = 0; i < contents.Blades; i++) items.Add(new Item($"i{floorNumber}-{++k}", "blade", Take(rooms), 0));

        var rows = grid.Select(r => new string(r)).ToArray();
        return new GeneratedFloor(new FloorMap(floorNumber, Catalog.Width, Catalog.Height, rows), start, monsters, items, rooms);
    }

    private static Monster Spawn(string id, Catalog.MonsterStats s, Pos pos) =>
        new(id, s.Kind, pos, s.Hp, s.Hp, s.Attack, s.Defence, s.Xp);

    private static void Carve(char[][] grid, Pos from, Pos to)
    {
        var (x, y) = (from.X, from.Y);
        while (true)
        {
            grid[y][x] = '.';
            if (x == to.X && y == to.Y) return;
            if (x != to.X) x += Math.Sign(to.X - x);
            else y += Math.Sign(to.Y - y);
        }
    }
}

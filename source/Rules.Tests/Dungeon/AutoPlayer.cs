using Academy.Rules.Dungeon;

namespace Academy.Rules.Tests.Dungeon;

/// <summary>
/// A simple greedy player that only uses what a real player can know (View + PermittedActions), so a
/// route it wins with is a route a person could play. Each turn, in order: drink when HP is at or below
/// 40%; attack an adjacent visible monster; descend when on the stairs and the floor holds nothing
/// worth taking; otherwise walk (breadth-first over seen floor) to the nearest target: the exit once the
/// boss is down, a visible monster, a seen item, the stairs once nothing else is known, or the edge
/// of the unexplored map; else wait.
/// </summary>
public static class AutoPlayer
{
    public static (IReadOnlyList<DungeonAction> Actions, DungeonState Final) Play(int seed, int maxTurns = 2000)
    {
        var s = DungeonRules.NewRun(seed);
        var actions = new List<DungeonAction>();
        while (s.Status == "playing" && actions.Count < maxTurns)
        {
            var action = Choose(s);
            var r = DungeonRules.Apply(s, action);
            if (!r.Accepted) throw new InvalidOperationException($"autoplayer chose a rejected action {action}: {r.Reason}");
            actions.Add(action);
            s = r.State;
        }
        return (actions, s);
    }

    public static DungeonAction Choose(DungeonState state)
    {
        var view = DungeonRules.View(state);
        var permitted = DungeonRules.PermittedActions(state);
        var me = view.Player;

        var drink = permitted.FirstOrDefault(a => a.Type == "use");
        if (drink is not null && me.Hp * 10 <= me.MaxHp * 4) return drink;

        foreach (var d in DungeonRules.DirectionOrder)
        {
            var p = Step(me.Pos, d);
            if (view.Monsters.Any(m => m.Pos == p)) return new DungeonAction("move", d);
        }

        bool Walkable(Pos p) => p.X >= 0 && p.Y >= 0 && p.X < view.Width && p.Y < view.Height
            && view.Rows[p.Y][p.X] is not ' ' and not '#';
        bool Frontier(Pos p) => DungeonRules.DirectionOrder.Select(d => Step(p, d))
            .Any(n => n.X >= 0 && n.Y >= 0 && n.X < view.Width && n.Y < view.Height && view.Rows[n.Y][n.X] == ' ');
        char TileAt(Pos p) => view.Rows[p.Y][p.X];

        var monsters = view.Monsters.Select(m => m.Pos).ToHashSet();
        var wanted = view.Items.Where(i => i.Kind != "potion" || me.Potions < Catalog.MaxPotions).Select(i => i.Pos).ToHashSet();
        var onStairs = TileAt(me.Pos) == '>';
        if (onStairs && monsters.Count == 0 && wanted.Count == 0 && permitted.Any(a => a.Type == "descend"))
            return new DungeonAction("descend");

        var goals = new List<Func<Pos, bool>>();
        if (view.BossDefeated) goals.Add(p => TileAt(p) == 'E');
        goals.Add(p => monsters.Contains(p));
        goals.Add(p => wanted.Contains(p));
        goals.Add(Frontier);
        goals.Add(p => TileAt(p) == '>');
        foreach (var goal in goals)
        {
            var first = FirstStep(me.Pos, goal, Walkable, monsters);
            if (first is not null) return new DungeonAction("move", first);
        }
        return onStairs ? new DungeonAction("descend") : new DungeonAction("wait");
    }

    /// <summary>The first direction of a shortest path to another tile matching `goal`, or null.</summary>
    private static string? FirstStep(Pos from, Func<Pos, bool> goal, Func<Pos, bool> walkable, HashSet<Pos> monsters)
    {
        var firstDir = new Dictionary<Pos, string>();
        var queue = new Queue<Pos>();
        foreach (var d in DungeonRules.DirectionOrder)
        {
            var p = Step(from, d);
            if (!walkable(p) || firstDir.ContainsKey(p)) continue;
            firstDir[p] = d;
            queue.Enqueue(p);
        }
        while (queue.Count > 0)
        {
            var p = queue.Dequeue();
            if (goal(p)) return firstDir[p];
            if (monsters.Contains(p)) continue;  // walk around monsters that are not the goal
            foreach (var d in DungeonRules.DirectionOrder)
            {
                var n = Step(p, d);
                if (!walkable(n) || firstDir.ContainsKey(n) || n == from) continue;
                firstDir[n] = firstDir[p];
                queue.Enqueue(n);
            }
        }
        return null;
    }

    private static Pos Step(Pos p, string d)
    {
        var (dx, dy) = DungeonRules.Directions[d];
        return new Pos(p.X + dx, p.Y + dy);
    }
}

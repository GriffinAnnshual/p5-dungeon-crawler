namespace Academy.Rules.Dungeon;

/// <summary>
/// Emberdeep rules. Apply(state, action) checks the action, applies the player's move, then lets the
/// monsters act. A rejection returns the unchanged state and a reason. Pure: no I/O, no clock, and the
/// only randomness is the seeded Rng carried inside the state, so the same seed and the same actions
/// always give the same game.
/// </summary>
public static class DungeonRules
{
    public static readonly IReadOnlyDictionary<string, (int Dx, int Dy)> Directions =
        new Dictionary<string, (int, int)>
        {
            ["north"] = (0, -1),
            ["east"] = (1, 0),
            ["south"] = (0, 1),
            ["west"] = (-1, 0),
        };

    /// <summary>The four directions in the fixed N, E, S, W order used everywhere.</summary>
    public static readonly IReadOnlyList<string> DirectionOrder = ["north", "east", "south", "west"];

    public static DungeonState NewRun(int seed)
    {
        var floor = Generator.Generate(seed, 1);
        var player = new Player(floor.Start, Catalog.PlayerHp, Catalog.PlayerHp, Catalog.PlayerAttack, Catalog.PlayerDefence,
            Level: 1, Xp: 0, Potions: 0, HasBlade: false);
        var seen = floor.Map.Rows.Select(r => new string('0', r.Length)).ToArray();
        return new DungeonState(seed, Rng.FromSeed(seed, 100), 0, floor.Map, player, floor.Monsters.ToArray(),
            floor.Items.ToArray(), seen, 0, 0, 0, false, "playing", ["You enter Emberdeep."]);
    }

    public static DungeonResult Apply(DungeonState state, DungeonAction? action)
    {
        if (state.Status != "playing") return Reject(state, "GAME_COMPLETE");
        if (!IsWellFormed(action)) return Reject(state, "INVALID_ACTION");

        var t = new TurnBuilder(state);
        switch (action!.Type)
        {
            case "move":
                var (dx, dy) = Directions[action.Direction!];
                var target = new Pos(state.Player.Pos.X + dx, state.Player.Pos.Y + dy);
                if (target.X < 0 || target.Y < 0 || target.X >= state.Floor.Width || target.Y >= state.Floor.Height)
                    return Reject(state, "EDGE");
                if (Tile(state.Floor, target) == '#') return Reject(state, "WALL");
                var monster = t.Monsters.FirstOrDefault(m => m.Pos == target);
                if (monster is not null) t.Attack(monster);
                else t.StepTo(target);
                break;
            case "use":
                if (state.Player.Potions == 0) return Reject(state, "NO_ITEM");
                break;
            case "descend":
                if (Tile(state.Floor, state.Player.Pos) != '>') return Reject(state, "NOT_ON_STAIRS");
                break;
            case "wait":
                t.Say("You wait.");
                break;
        }
        if (action.Type != "descend") t.MonstersAct();
        return new DungeonResult(true, null, t.Build());
    }

    internal static char Tile(FloorMap map, Pos p) => map.Rows[p.Y][p.X];

    private static bool IsWellFormed(DungeonAction? a) => a?.Type switch
    {
        "move" => a.Direction is not null && Directions.ContainsKey(a.Direction),
        "use" => a.Item == "potion",
        "wait" or "descend" => true,
        _ => false,
    };

    private static DungeonResult Reject(DungeonState state, string reason) => new(false, reason, state);

    /// <summary>Working copy for one turn: copies the input's lists so the input is never changed.</summary>
    private sealed class TurnBuilder(DungeonState s)
    {
        public readonly int Turn = s.Turn + 1;
        public Player Player = s.Player;
        public List<Monster> Monsters = s.Monsters.ToList();
        public readonly List<Item> Items = s.Items.ToList();
        public readonly List<string> Log = s.Log.ToList();
        public uint Rng = s.Rng;
        public int Gold = s.Gold;
        public int Kills = s.Kills;

        public void Say(string line) => Log.Add(line);

        public void StepTo(Pos target)
        {
            Player = Player with { Pos = target };
            foreach (var item in Items.Where(i => i.Pos == target).ToList()) PickUp(item);
        }

        public void Attack(Monster monster)
        {
            var name = Catalog.Stats(monster.Kind).Name;
            var hit = Combat.Hit(Player.Attack, monster.Defence, Rng);
            Rng = hit.Rng;
            Say(hit.Critical ? $"You land a critical hit on the {name} for {hit.Damage}!" : $"You hit the {name} for {hit.Damage}.");
            var index = Monsters.IndexOf(monster);
            if (monster.Hp - hit.Damage > 0)
            {
                Monsters[index] = monster with { Hp = monster.Hp - hit.Damage };
                return;
            }
            Monsters.RemoveAt(index);
            Kills++;
            Player = Player with { Xp = Player.Xp + monster.Xp };
            Say($"The {name} dies.");
        }

        public void MonstersAct()
        {
            var result = MonsterTurns.Run(s.Floor, Player, Monsters, Turn, Rng);
            Player = result.Player;
            Monsters = result.Monsters.ToList();
            Rng = result.Rng;
            Log.AddRange(result.Log);
        }

        private void PickUp(Item item)
        {
            switch (item.Kind)
            {
                case "gold":
                    Gold += item.Amount;
                    Items.Remove(item);
                    Say($"You pick up {item.Amount} gold.");
                    break;
                case "potion" when Player.Potions >= Catalog.MaxPotions:
                    Say("Your bag is full; the potion stays here.");
                    break;
                case "potion":
                    Player = Player with { Potions = Player.Potions + 1 };
                    Items.Remove(item);
                    Say("You pick up a potion.");
                    break;
                case "blade" when Player.HasBlade:
                    Say("You already carry the Ember blade.");
                    break;
                case "blade":
                    Player = Player with { Attack = Player.Attack + Catalog.BladeAttack, HasBlade = true };
                    Items.Remove(item);
                    Say($"You take the Ember blade (+{Catalog.BladeAttack} attack).");
                    break;
            }
        }

        public DungeonState Build() => s with
        {
            Turn = Turn,
            Rng = Rng,
            Player = Player,
            Monsters = Monsters.ToArray(),
            Items = Items.ToArray(),
            Gold = Gold,
            Kills = Kills,
            Score = Catalog.Score(Gold, Kills, s.BossDefeated),
            Log = Log.TakeLast(Catalog.LogLines).ToArray(),
        };
    }
}

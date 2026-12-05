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
        return new DungeonState(seed, Rng.FromSeed(seed, 100), 0, floor.Map, player, floor.Monsters.ToArray(),
            floor.Items.ToArray(), Visibility.Visible(floor.Map, floor.Start), 0, 0, 0, false, "playing", ["You enter Emberdeep."]);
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
                if (state.Player.Hp >= state.Player.MaxHp) return Reject(state, "FULL_HP");
                t.Drink();
                break;
            case "descend":
                if (Tile(state.Floor, state.Player.Pos) != '>') return Reject(state, "NOT_ON_STAIRS");
                t.Descend();
                break;
            case "wait":
                t.Say("You wait.");
                break;
        }
        // Monsters act after every action except arriving on a new floor, and not once the run is won.
        if (action.Type != "descend" && t.Status == "playing") t.MonstersAct();
        if (t.Player.Hp <= 0)
        {
            t.Status = "lost";
            t.Say($"You fall on floor {t.Floor.Number}.");
        }
        return new DungeonResult(true, null, t.Build());
    }

    /// <summary>
    /// Every action Apply would accept right now, in a fixed order: drink (only when hurt and holding a
    /// potion), moves N/E/S/W (a move into a monster is an attack), descend (on the stairs), wait.
    /// </summary>
    public static IReadOnlyList<DungeonAction> PermittedActions(DungeonState s)
    {
        if (s.Status != "playing") return [];
        var actions = new List<DungeonAction>();
        if (s.Player.Potions > 0 && s.Player.Hp < s.Player.MaxHp) actions.Add(new DungeonAction("use", Item: "potion"));
        foreach (var d in DirectionOrder)
        {
            var p = MonsterTurns.Offset(s.Player.Pos, d);
            if (p.X >= 0 && p.Y >= 0 && p.X < s.Floor.Width && p.Y < s.Floor.Height && Tile(s.Floor, p) != '#')
                actions.Add(new DungeonAction("move", d));
        }
        if (Tile(s.Floor, s.Player.Pos) == '>') actions.Add(new DungeonAction("descend"));
        actions.Add(new DungeonAction("wait"));
        return actions;
    }

    /// <summary>
    /// What the browser may see: tiles never seen are ' ', monsters only when visible right now, items
    /// only on seen tiles. The full map and hidden monsters never leave the server.
    /// </summary>
    public static DungeonView View(DungeonState s)
    {
        var visible = Visibility.Visible(s.Floor, s.Player.Pos);
        var rows = s.Floor.Rows.Select((row, y) => new string(row.Select((c, x) => s.Seen[y][x] == '1' ? c : ' ').ToArray())).ToArray();
        return new DungeonView(s.Floor.Number, s.Floor.Width, s.Floor.Height, rows, visible, s.Player,
            s.Monsters.Where(m => visible[m.Pos.Y][m.Pos.X] == '1').ToArray(),
            s.Items.Where(i => s.Seen[i.Pos.Y][i.Pos.X] == '1').ToArray(),
            s.Gold, s.Kills, s.Score, s.Turn, s.BossDefeated, s.Status, s.Log);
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
        public FloorMap Floor = s.Floor;
        public IReadOnlyList<string> Seen = s.Seen;
        public Player Player = s.Player;
        public List<Monster> Monsters = s.Monsters.ToList();
        public List<Item> Items = s.Items.ToList();
        public readonly List<string> Log = s.Log.ToList();
        public uint Rng = s.Rng;
        public int Gold = s.Gold;
        public int Kills = s.Kills;
        public bool BossDefeated = s.BossDefeated;
        public string Status = s.Status;

        public void Say(string line) => Log.Add(line);

        public void StepTo(Pos target)
        {
            Player = Player with { Pos = target };
            foreach (var item in Items.Where(i => i.Pos == target).ToList()) PickUp(item);
            if (Tile(Floor, target) != 'E') return;
            if (BossDefeated)
            {
                Status = "won";
                Say("You escaped Emberdeep!");
            }
            else
            {
                Say("The way out is sealed while the Warden lives.");
            }
        }

        public void Drink()
        {
            var healed = Math.Min(Catalog.PotionHeal, Player.MaxHp - Player.Hp);
            Player = Player with { Hp = Player.Hp + healed, Potions = Player.Potions - 1 };
            Say($"You drink a potion (+{healed} HP).");
        }

        public void Descend()
        {
            var next = Generator.Generate(s.Seed, Floor.Number + 1);
            Floor = next.Map;
            Player = Player with { Pos = next.Start };
            Monsters = next.Monsters.ToList();
            Items = next.Items.ToList();
            Seen = next.Map.Rows.Select(r => new string('0', r.Length)).ToArray();  // merged with the view in Build
            Say($"You descend to floor {Floor.Number}.");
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
            if (monster.Kind == "warden")
            {
                BossDefeated = true;
                Say($"The {name} falls! The way out is open.");
            }
            else
            {
                Say($"The {name} dies.");
            }
            while (Player.Level - 1 < Catalog.LevelThresholds.Count && Player.Xp >= Catalog.LevelThresholds[Player.Level - 1])
            {
                Player = Player with
                {
                    Level = Player.Level + 1,
                    MaxHp = Player.MaxHp + Catalog.LevelHp,
                    Hp = Player.Hp + Catalog.LevelHp,
                    Attack = Player.Attack + Catalog.LevelAttack,
                };
                Say($"You reach level {Player.Level}!");
            }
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
            Floor = Floor,
            Seen = Visibility.MergeSeen(Seen, Visibility.Visible(Floor, Player.Pos)),
            BossDefeated = BossDefeated,
            Status = Status,
            Player = Player,
            Monsters = Monsters.ToArray(),
            Items = Items.ToArray(),
            Gold = Gold,
            Kills = Kills,
            Score = Catalog.Score(Gold, Kills, BossDefeated),
            Log = Log.TakeLast(Catalog.LogLines).ToArray(),
        };
    }
}

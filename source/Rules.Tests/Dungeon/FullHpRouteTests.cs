using System.Text.Json;
using System.Text.Json.Nodes;
using Academy.Rules.Dungeon;
using Xunit;

namespace Academy.Rules.Tests.Dungeon;

/// <summary>
/// A short recorded route that ends with the player at full health and carrying a potion, so the HTTP
/// checks can prove the FULL_HP rejection over the real API (the golden route never reaches that state).
/// Regenerate with WRITE_FULL_HP=1 after a deliberate rules change.
/// </summary>
public class FullHpRouteTests
{
    private const string FileName = "emberdeep-full-hp.json";

    private sealed record FullHpRoute(int Seed, DungeonAction[] Actions);

    private static bool FullWithPotion(DungeonState s) =>
        s.Status == "playing" && s.Player.Potions > 0 && s.Player.Hp == s.Player.MaxHp;

    private static FullHpRoute Load() => JsonSerializer.Deserialize<FullHpRoute>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", FileName)), TestDungeons.Json)!;

    [Fact]
    public void Route_ends_at_full_hp_with_a_potion_and_drinking_is_rejected()
    {
        var route = Load();
        var s = DungeonRules.NewRun(route.Seed);
        foreach (var (action, i) in route.Actions.Select((a, i) => (a, i)))
        {
            var r = DungeonRules.Apply(s, action);
            Assert.True(r.Accepted, $"action {i} {action} rejected: {r.Reason}");
            s = r.State;
        }
        Assert.True(FullWithPotion(s), $"route ends with {s.Player.Hp}/{s.Player.MaxHp} HP and {s.Player.Potions} potions");
        var drink = DungeonRules.Apply(s, new DungeonAction("use", Item: "potion"));
        Assert.Equal((false, "FULL_HP"), (drink.Accepted, drink.Reason));
    }

    [Fact]
    public void Write_full_hp_fixture_when_asked()
    {
        if (Environment.GetEnvironmentVariable("WRITE_FULL_HP") != "1") return;
        foreach (var seed in Enumerable.Range(1, 100))
        {
            var s = DungeonRules.NewRun(seed);
            var actions = new List<DungeonAction>();
            while (s.Status == "playing" && actions.Count < 400 && !FullWithPotion(s))
            {
                var a = AutoPlayer.Choose(s);
                actions.Add(a);
                s = DungeonRules.Apply(s, a).State;
            }
            if (!FullWithPotion(s)) continue;
            var json = JsonSerializer.SerializeToNode(new FullHpRoute(seed, actions.ToArray()), TestDungeons.Json)!.AsObject();
            foreach (var a in json["actions"]!.AsArray().Select(n => n!.AsObject()))
                foreach (var key in a.Where(p => p.Value is null).Select(p => p.Key).ToList()) a.Remove(key);
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(dir.FullName, "Academy.slnx"))) dir = dir.Parent!;
            File.WriteAllText(Path.Combine(dir.FullName, "fixtures", FileName), json.ToJsonString() + "\n");
            return;
        }
        Assert.Fail("no seed in 1..100 reached full health with a potion");
    }
}

using System.Text.Json;
using System.Text.Json.Nodes;
using Academy.Rules.Dungeon;
using Xunit;

namespace Academy.Rules.Tests.Dungeon;

/// <summary>
/// The golden route: a recorded list of actions that wins Emberdeep on the reference seed. The HTTP
/// checks and the browser test replay it, so it stands in for the course's "East, East, South, South
/// wins with score 10". Regenerate with WRITE_GOLDEN=1 (only after a deliberate rules change).
/// </summary>
public class GoldenRouteTests
{
    private const string FileName = "emberdeep-golden.json";

    private sealed record Golden(int Seed, DungeonAction[] Actions, int FinalScore, int FinalTurn, int FinalFloor, string Status);

    private static Golden Load() => JsonSerializer.Deserialize<Golden>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", FileName)), TestDungeons.Json)!;

    [Fact]
    public void Golden_route_replays_to_a_win()
    {
        var golden = Load();
        var s = DungeonRules.NewRun(golden.Seed);
        foreach (var (action, i) in golden.Actions.Select((a, i) => (a, i)))
        {
            var r = DungeonRules.Apply(s, action);
            Assert.True(r.Accepted, $"action {i} {action} rejected: {r.Reason}");
            s = r.State;
        }
        Assert.Equal(("won", golden.FinalScore, golden.FinalTurn, 3), (s.Status, s.Score, s.Turn, s.Floor.Number));
        Assert.Equal(golden.Status, s.Status);
    }

    [Fact]
    public void AutoPlayer_reproduces_the_golden_route()
    {
        var golden = Load();
        Assert.Equal(golden.Actions, AutoPlayer.Play(golden.Seed).Actions);
    }

    [Fact]
    public void The_game_stays_winnable_for_a_simple_player()
    {
        // Balance guard: the greedy autoplayer (no retreating) must win at least 40 of seeds 1-100.
        var wins = Enumerable.Range(1, 100).Count(seed => AutoPlayer.Play(seed).Final.Status == "won");
        Assert.InRange(wins, 40, 100);
    }

    [Fact]
    public void Write_golden_fixture_when_asked()
    {
        if (Environment.GetEnvironmentVariable("WRITE_GOLDEN") != "1") return;
        foreach (var seed in Enumerable.Range(1, 100))
        {
            var (actions, final) = AutoPlayer.Play(seed);
            if (final.Status != "won") continue;
            var golden = new Golden(seed, actions.ToArray(), final.Score, final.Turn, final.Floor.Number, final.Status);
            var json = JsonSerializer.SerializeToNode(golden, TestDungeons.Json)!.AsObject();
            foreach (var a in json["actions"]!.AsArray().Select(n => n!.AsObject()))
                foreach (var key in a.Where(p => p.Value is null).Select(p => p.Key).ToList()) a.Remove(key);
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(dir.FullName, "Academy.slnx"))) dir = dir.Parent!;
            File.WriteAllText(Path.Combine(dir.FullName, "fixtures", FileName),
                json.ToJsonString(new JsonSerializerOptions { WriteIndented = false }) + "\n");
            return;
        }
        Assert.Fail("no seed in 1..100 was won by the autoplayer");
    }
}

using System.Text.Json.Serialization;
using Academy.Rules.Dungeon;

namespace Academy.Api.Dungeon;

/// <summary>The second board: the Emberdeep dungeon crawler, beside the unchanged reference board.</summary>
public static class DungeonBoard
{
    public const string Id = Catalog.BoardId;
}

/// <summary>What is stored: the whole run, including the parts the player has not seen.</summary>
public sealed record DungeonSession(string SessionId, string BoardId, DungeonState State);

/// <summary>
/// The only shape returned to callers: { sessionId, boardId, view, permitted, id }. The view hides
/// unseen tiles and monsters, so the browser never holds the full map.
/// </summary>
public sealed record DungeonEnvelope(string SessionId, string BoardId, DungeonView View, IReadOnlyList<DungeonAction> Permitted)
{
    [JsonPropertyName("id")]
    public string Id => SessionId;

    public static DungeonEnvelope From(DungeonSession s) =>
        new(s.SessionId, s.BoardId, DungeonRules.View(s.State), DungeonRules.PermittedActions(s.State));
}

/// <summary>Storage contract for dungeon sessions (same Sessions table as the reference board).</summary>
public interface IDungeonStore
{
    /// <summary>Only rows whose BoardId is "emberdeep"; anything else is null.</summary>
    Task<DungeonSession?> LoadAsync(string id);
    Task SaveAsync(DungeonSession session, bool failAfterWrite = false);
}

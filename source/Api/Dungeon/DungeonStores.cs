using System.Collections.Concurrent;
using System.Text.Json;
using Academy.Rules.Dungeon;
using Microsoft.EntityFrameworkCore;

namespace Academy.Api.Dungeon;

/// <summary>
/// Dungeon sessions in the existing Sessions table: BoardId "emberdeep", StateJson = the whole
/// DungeonState. No schema change. Scoped, like GameDb and SqliteStore.
/// </summary>
public sealed class SqliteDungeonStore(GameDb db) : IDungeonStore
{
    public async Task<DungeonSession?> LoadAsync(string id)
    {
        var row = await db.Sessions.AsNoTracking()
            .SingleOrDefaultAsync(s => s.SessionId == id && s.BoardId == DungeonBoard.Id);
        return row is null ? null : DungeonMapping.FromRow(row);
    }

    public async Task SaveAsync(DungeonSession session, bool failAfterWrite = false)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var mapped = DungeonMapping.ToRow(session);
        var row = await db.Sessions.SingleOrDefaultAsync(s => s.SessionId == session.SessionId);
        if (row is null)
        {
            db.Sessions.Add(mapped);
        }
        else
        {
            row.BoardId = mapped.BoardId;
            row.StateJson = mapped.StateJson;
        }

        await db.SaveChangesAsync();
        // Same teaching failure as the supplied store: written but not committed, so it rolls back.
        if (failAfterWrite) throw new SaveFailure();
        await transaction.CommitAsync();
    }
}

/// <summary>In-memory dungeon sessions (STORE=memory or traced); a singleton.</summary>
public sealed class MemoryDungeonStore : IDungeonStore
{
    private readonly ConcurrentDictionary<string, DungeonSession> sessions = new();

    public Task<DungeonSession?> LoadAsync(string id) =>
        Task.FromResult(sessions.TryGetValue(id, out var session) ? session : null);

    public Task SaveAsync(DungeonSession session, bool failAfterWrite = false)
    {
        sessions.TryGetValue(session.SessionId, out var previous);
        sessions[session.SessionId] = session;
        if (failAfterWrite)
        {
            if (previous is null) sessions.TryRemove(session.SessionId, out _);
            else sessions[session.SessionId] = previous;
            throw new SaveFailure();
        }
        return Task.CompletedTask;
    }
}

public static class DungeonMapping
{
    public static SessionRow ToRow(DungeonSession s) => new()
    {
        SessionId = s.SessionId,
        BoardId = s.BoardId,
        StateJson = JsonSerializer.Serialize(s.State, SessionMapping.Json),
    };

    public static DungeonSession FromRow(SessionRow row) =>
        new(row.SessionId, row.BoardId,
            JsonSerializer.Deserialize<DungeonState>(row.StateJson, SessionMapping.Json)
                ?? throw new InvalidOperationException($"Session {row.SessionId} has empty state."));
}

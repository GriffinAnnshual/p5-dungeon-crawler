using System.Text.Json;
using Academy.Rules.Dungeon;

namespace Academy.Api.Dungeon;

/// <summary>
/// HTTP handlers for Emberdeep sessions. Same pattern as the supplied routes: check the body shape
/// (400), load (404), apply the rules (409 on a rejection), save, respond with the view only.
/// </summary>
public static class DungeonRoutes
{
    private const string Shape =
        "Expected { \"type\": \"move\", \"direction\": \"north|east|south|west\" }, { \"type\": \"wait\" }, " +
        "{ \"type\": \"use\", \"item\": \"potion\" } or { \"type\": \"descend\" }.";

    /// <summary>POST /api/sessions { "boardId": "emberdeep", "seed"?: int } -> 201 + Location.</summary>
    public static async Task<IResult> Create(HttpContext context, JsonElement body, IDungeonStore store)
    {
        int seed;
        if (!body.TryGetProperty("seed", out var seedProp)) seed = Random.Shared.Next();
        else if (seedProp.ValueKind != JsonValueKind.Number || !seedProp.TryGetInt32(out seed))
            return Routes.Error(context, 400, "INVALID_REQUEST", "seed must be a whole number between -2147483648 and 2147483647.");

        var session = new DungeonSession(Guid.NewGuid().ToString("N"), DungeonBoard.Id, DungeonRules.NewRun(seed));
        await store.SaveAsync(session);
        return Results.Json(DungeonEnvelope.From(session), SessionMapping.Json, statusCode: 201)
            .WithLocation($"/api/sessions/{session.SessionId}");
    }

    public static IResult Get(DungeonSession session) => Results.Json(DungeonEnvelope.From(session), SessionMapping.Json);

    /// <summary>POST /api/sessions/{id}/actions for a dungeon session (already loaded by the dispatcher).</summary>
    public static async Task<IResult> Act(HttpContext context, DungeonSession session, IDungeonStore store, TrainingFailures failures)
    {
        var body = await RequestParser.ReadObjectAsync(context);
        var action = body is null ? null : Parse(body.Value);
        if (action is null) return Routes.Error(context, 400, "INVALID_REQUEST", Shape);

        var failAfterWrite = failures.Requested(context);
        var result = DungeonRules.Apply(session.State, action);
        if (!result.Accepted)
        {
            return result.Reason switch
            {
                "GAME_COMPLETE" => Routes.Error(context, 409, "GAME_COMPLETE", "The run is over; start a new run. Confirmed state is unchanged."),
                "INVALID_ACTION" => Routes.Error(context, 400, "INVALID_REQUEST", Shape),
                var reason => Routes.Error(context, 409, "ILLEGAL_ACTION", $"Action rejected ({reason}); confirmed state is unchanged."),
            };
        }

        var updated = session with { State = result.State };
        await store.SaveAsync(updated, failAfterWrite);
        return Get(updated);
    }

    /// <summary>
    /// POST /api/sessions/{id}/hint for a dungeon session: sends only the STORED run's view and the rules'
    /// permitted actions (anything in the request body is ignored). Advice is never applied or saved.
    /// </summary>
    public static async Task<IResult> Hint(HttpContext context, DungeonSession session, HintClient hints)
    {
        var reply = await hints.AskDungeonAsync(DungeonRules.View(session.State), DungeonRules.PermittedActions(session.State),
            session.State.Turn, context.TraceIdentifier);
        if (reply is null)
            return Routes.Error(context, 503, "HINT_UNAVAILABLE", "The hint service is unavailable; game state is unchanged.");
        reply["requestId"] = context.TraceIdentifier;
        return Results.Json(reply);
    }

    /// <summary>A well-shaped action, or null. Unknown extra fields are ignored.</summary>
    public static DungeonAction? Parse(JsonElement body)
    {
        if (!RequestParser.TryGetString(body, "type", out var type)) return null;
        switch (type)
        {
            case "move":
                return RequestParser.TryGetString(body, "direction", out var direction) && DungeonRules.Directions.ContainsKey(direction)
                    ? new DungeonAction("move", direction) : null;
            case "use":
                return RequestParser.TryGetString(body, "item", out var item) && item == "potion"
                    ? new DungeonAction("use", Item: "potion") : null;
            case "wait":
            case "descend":
                return new DungeonAction(type);
            default:
                return null;
        }
    }

    private static IResult WithLocation(this IResult result, string location) => new LocatedResult(result, location);

    private sealed class LocatedResult(IResult inner, string location) : IResult
    {
        public Task ExecuteAsync(HttpContext context)
        {
            context.Response.Headers.Location = location;
            return inner.ExecuteAsync(context);
        }
    }
}

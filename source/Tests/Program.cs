using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using static FixtureSupport;

// HTTP integration tests: routing, JSON parsing, dependency injection, the real rule library and the
// SQLite store, through a real local Kestrel process. Run with run.py (it supplies BASE_URL).

var client = CreateClient();

// --- Supplied accepted flow ---------------------------------------------------------------------
var created = await client.PostAsJsonAsync("/api/sessions", new { boardId = "reference" });
Check((int)created.StatusCode == 201, "create returns 201");
var session = await ReadJsonAsync(created);
var id = session["sessionId"]!.GetValue<string>();
Check(JsonNode.DeepEquals(session["state"], FixtureState("F01")), "created state equals F01");

var east = await MoveAsync(client, id, "east");
Check((int)east.StatusCode == 200, "legal East returns 200");
var confirmed = await ReadJsonAsync(east);
Check(confirmed["state"]!["position"]!["x"]!.GetValue<int>() == 1, "East moves to x=1");
Check(confirmed["state"]!["movesRemaining"]!.GetValue<int>() == 5, "East leaves five moves");
Check(JsonNode.DeepEquals(confirmed, await GetSessionAsync(client, id)), "subsequent GET equals the confirmed envelope");

// --- Rejected flow ------------------------------------------------------------------------------
// >>> W5.06 owned: domain rejection and malformed JSON assertions
// South after East hits the centre wall: 409 ILLEGAL_ACTION and nothing stored changes.
var south = await MoveAsync(client, id, "south");
Check((int)south.StatusCode == 409, "South into the wall returns 409");
CheckError(await ReadJsonAsync(south), "ILLEGAL_ACTION", "South into the wall");
Check(JsonNode.DeepEquals(confirmed, await GetSessionAsync(client, id)), "GET after the wall equals the confirmed envelope");

// Raw "{" cannot be produced by serialising an object, so StringContent is used.
var malformed = await client.PostAsync($"/api/sessions/{id}/actions",
    new StringContent("{", Encoding.UTF8, "application/json"));
Check((int)malformed.StatusCode == 400, "malformed JSON returns 400");
CheckError(await ReadJsonAsync(malformed), "INVALID_REQUEST", "malformed JSON");
Check(JsonNode.DeepEquals(confirmed, await GetSessionAsync(client, id)), "GET after malformed JSON equals the confirmed envelope");

// Independently chosen case: a well-formed body with an unknown direction is input, not a rule: 400.
var unknown = await MoveAsync(client, id, "up");
Check((int)unknown.StatusCode == 400, "unknown direction 'up' returns 400");
CheckError(await ReadJsonAsync(unknown), "INVALID_REQUEST", "unknown direction");
Check(JsonNode.DeepEquals(confirmed, await GetSessionAsync(client, id)), "GET after the unknown direction is unchanged");
// <<< W5.06 owned

// --- Supplied atomic save check (only when the host runs with TRAINING_FAILURES=1) ---------------
if (Environment.GetEnvironmentVariable("TRAINING_FAILURES") == "1")
{
    var request = new HttpRequestMessage(HttpMethod.Post, $"/api/sessions/{id}/actions")
    {
        Content = JsonContent.Create(new { type = "move", direction = "east" }),
    };
    request.Headers.Add("X-Training-Failure", "after-write");
    var failed = await client.SendAsync(request);
    Check((int)failed.StatusCode == 500, "after-write failure returns 500");
    CheckError(await ReadJsonAsync(failed), "SAVE_FAILED", "after-write failure");
    Check(JsonNode.DeepEquals(confirmed, await GetSessionAsync(client, id)), "GET after SAVE_FAILED keeps every confirmed field");
}

// >>> P5 owned: Emberdeep
// The dungeon board through the same routes, error contract and storage. The golden route (recorded by
// Rules.Tests/Dungeon/GoldenRouteTests) is replayed over HTTP and must win with its recorded score.
var golden = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "emberdeep-golden.json")))!;
var goldenSeed = golden["seed"]!.GetValue<int>();
var goldenActions = golden["actions"]!.AsArray().Select(a => a!.DeepClone()).ToList();

Task<HttpResponseMessage> ActAsync(string sessionId, string json) =>
    client.PostAsync($"/api/sessions/{sessionId}/actions", new StringContent(json, Encoding.UTF8, "application/json"));
Task<HttpResponseMessage> CreateDungeonAsync(string json) =>
    client.PostAsync("/api/sessions", new StringContent(json, Encoding.UTF8, "application/json"));

var dungeonCreated = await CreateDungeonAsync($$"""{ "boardId": "emberdeep", "seed": {{goldenSeed}} }""");
Check((int)dungeonCreated.StatusCode == 201, "emberdeep: create returns 201");
var dungeon = await ReadJsonAsync(dungeonCreated);
var did = dungeon["sessionId"]!.GetValue<string>();
Check(dungeonCreated.Headers.Location?.ToString() == $"/api/sessions/{did}", "emberdeep: Location names the session");
Check(dungeon["boardId"]!.GetValue<string>() == "emberdeep" && dungeon["id"]!.GetValue<string>() == did, "emberdeep: envelope has boardId and id");
var view = dungeon["view"]!;
Check(view["floor"]!.GetValue<int>() == 1 && view["status"]!.GetValue<string>() == "playing"
      && view["player"]!["hp"]!.GetValue<int>() == 20, "emberdeep: starts on floor 1, playing, 20 HP");
Check(dungeon["state"] is null && view["monsters"] is JsonArray, "emberdeep: only the view is returned, never the full state");
Check(JsonNode.DeepEquals(dungeon, await GetSessionAsync(client, did)), "emberdeep: GET equals the created envelope");

var lastConfirmed = dungeon;
async Task<JsonNode> AcceptAsync(JsonNode action, string what)
{
    var response = await ActAsync(did, action.ToJsonString());
    if ((int)response.StatusCode != 200)
        Check(false, $"{what}: {action.ToJsonString()} returned {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
    return await ReadJsonAsync(response);
}
async Task RejectedAsync(string json, int status, string code, string what)
{
    var response = await ActAsync(did, json);
    Check((int)response.StatusCode == status, $"{what} returns {status}");
    var body = await ReadJsonAsync(response);
    CheckError(body, code, what);
    Check(JsonNode.DeepEquals(lastConfirmed, await GetSessionAsync(client, did)), $"GET after {what} is unchanged");
}

lastConfirmed = await AcceptAsync(goldenActions[0], "emberdeep: first golden action");
Check(JsonNode.DeepEquals(lastConfirmed, await GetSessionAsync(client, did)), "emberdeep: GET equals the first accepted action");

await RejectedAsync("{", 400, "INVALID_REQUEST", "emberdeep: malformed JSON");
await RejectedAsync("""{ "type": "jump" }""", 400, "INVALID_REQUEST", "emberdeep: unknown type 'jump'");
await RejectedAsync("""{ "type": "move", "direction": "up" }""", 400, "INVALID_REQUEST", "emberdeep: unknown direction 'up'");
await RejectedAsync("""{ "type": "use", "item": "sword" }""", 400, "INVALID_REQUEST", "emberdeep: unknown item 'sword'");
await RejectedAsync("""{ "type": "descend" }""", 409, "ILLEGAL_ACTION", "emberdeep: descend off the stairs");

// Replay the rest of the route; the first time a wall is next to the player, walk into it once.
var offsets = new Dictionary<string, (int Dx, int Dy)> { ["north"] = (0, -1), ["east"] = (1, 0), ["south"] = (0, 1), ["west"] = (-1, 0) };
var wallChecked = false;
foreach (var action in goldenActions.Skip(1))
{
    if (!wallChecked)
    {
        var v = lastConfirmed["view"]!;
        var (px, py) = (v["player"]!["pos"]!["x"]!.GetValue<int>(), v["player"]!["pos"]!["y"]!.GetValue<int>());
        var rows = v["rows"]!.AsArray().Select(r => r!.GetValue<string>()).ToList();
        foreach (var (dir, (dx, dy)) in offsets)
        {
            if (rows[py + dy][px + dx] != '#') continue;
            var response = await ActAsync(did, $$"""{ "type": "move", "direction": "{{dir}}" }""");
            Check((int)response.StatusCode == 409, $"emberdeep: move {dir} into a wall returns 409");
            var body = await ReadJsonAsync(response);
            CheckError(body, "ILLEGAL_ACTION", "emberdeep: wall");
            Check(body["message"]!.GetValue<string>().Contains("WALL"), "emberdeep: wall message names WALL");
            Check(JsonNode.DeepEquals(lastConfirmed, await GetSessionAsync(client, did)), "emberdeep: GET after the wall is unchanged");
            wallChecked = true;
            break;
        }
    }
    lastConfirmed = await AcceptAsync(action, "emberdeep: golden route");
}
Check(wallChecked, "emberdeep: the wall rejection was exercised");
var finalView = lastConfirmed["view"]!;
Check(finalView["status"]!.GetValue<string>() == "won", "emberdeep: the golden route ends won");
Check(finalView["score"]!.GetValue<int>() == golden["finalScore"]!.GetValue<int>(), $"emberdeep: final score {golden["finalScore"]}");
Check(finalView["floor"]!.GetValue<int>() == 3 && finalView["bossDefeated"]!.GetValue<bool>(), "emberdeep: won on floor 3 with the boss defeated");
Check(JsonNode.DeepEquals(lastConfirmed, await GetSessionAsync(client, did)), "emberdeep: GET agrees with the win");
await RejectedAsync("""{ "type": "wait" }""", 409, "GAME_COMPLETE", "emberdeep: wait after the win");
await RejectedAsync("""{ "type": "move", "direction": "east" }""", 409, "GAME_COMPLETE", "emberdeep: move after the win");

// Drinking at full health is refused (FULL_HP) and keeps the potion. The golden route never holds a potion at
// full health, so a short recorded route (Rules.Tests/Dungeon/FullHpRouteTests) is replayed in its own session.
var fullHp = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "emberdeep-full-hp.json")))!;
var fullHpRun = await ReadJsonAsync(await CreateDungeonAsync($$"""{ "boardId": "emberdeep", "seed": {{fullHp["seed"]!.GetValue<int>()}} }"""));
var fullHpId = fullHpRun["sessionId"]!.GetValue<string>();
var fullHpConfirmed = fullHpRun;
foreach (var action in fullHp["actions"]!.AsArray())
{
    var step = await ActAsync(fullHpId, action!.ToJsonString());
    Check((int)step.StatusCode == 200, $"emberdeep full-hp route: {action.ToJsonString()} returns 200");
    fullHpConfirmed = await ReadJsonAsync(step);
}
var fullHpPlayer = fullHpConfirmed["view"]!["player"]!;
Check(fullHpPlayer["potions"]!.GetValue<int>() > 0 && fullHpPlayer["hp"]!.GetValue<int>() == fullHpPlayer["maxHp"]!.GetValue<int>(),
    "emberdeep full-hp route: ends at full health holding a potion");
var refusedDrink = await ActAsync(fullHpId, """{ "type": "use", "item": "potion" }""");
Check((int)refusedDrink.StatusCode == 409, "emberdeep: drinking at full health returns 409");
var refusedBody = await ReadJsonAsync(refusedDrink);
CheckError(refusedBody, "ILLEGAL_ACTION", "emberdeep: full health");
Check(refusedBody["message"]!.GetValue<string>().Contains("FULL_HP"), "emberdeep: full-health message names FULL_HP");
Check(JsonNode.DeepEquals(fullHpConfirmed, await GetSessionAsync(client, fullHpId)), "emberdeep: GET after the refused drink is unchanged (potion kept)");
Check(!fullHpConfirmed["permitted"]!.AsArray().Any(p => p?["type"]?.GetValue<string>() == "use"), "emberdeep: drinking is not offered at full health");

// Hints: advice for the STORED run only, never applied. The runner does not know the hint mode (rehearse
// runs these checks under success, validation and timeout), so only mode-neutral facts are checked here;
// hint-server/dungeon-advisor.test.mjs covers each mode.
static bool SameAction(JsonNode? a, JsonNode? b) =>
    a?["type"]?.GetValue<string>() == b?["type"]?.GetValue<string>()
    && a?["direction"]?.GetValue<string>() == b?["direction"]?.GetValue<string>()
    && a?["item"]?.GetValue<string>() == b?["item"]?.GetValue<string>();
var hintRun = await ReadJsonAsync(await CreateDungeonAsync($$"""{ "boardId": "emberdeep", "seed": {{goldenSeed}} }"""));
var hintId = hintRun["sessionId"]!.GetValue<string>();
var beforeHint = await GetSessionAsync(client, hintId);
var hintResponse = await client.PostAsync($"/api/sessions/{hintId}/hint",
    new StringContent("""{ "view": { "floor": 3 }, "state": { "player": { "hp": 1 } } }""", Encoding.UTF8, "application/json"));
Check((int)hintResponse.StatusCode == 200, "emberdeep hint: returns 200");
var hintBody = await ReadJsonAsync(hintResponse);
var hintSource = hintBody["source"]?.GetValue<string>();
Check(hintSource is "model" or "fallback", $"emberdeep hint: source is {hintSource}");
Check(!string.IsNullOrWhiteSpace(hintBody["requestId"]?.GetValue<string>()), "emberdeep hint: requestId present");
var hintAction = hintBody["hint"]?["action"];
Check(beforeHint["permitted"]!.AsArray().Any(p => SameAction(p, hintAction)), $"emberdeep hint: {hintAction?.ToJsonString()} is a permitted action of the stored run");
var explanation = hintBody["hint"]?["explanation"]?.GetValue<string>() ?? "";
Check(explanation.Length is >= 1 and <= 160, "emberdeep hint: explanation is 1-160 characters");
Check(JsonNode.DeepEquals(beforeHint, await GetSessionAsync(client, hintId)), "emberdeep hint: GET after the hint is unchanged (advice is never applied)");
var wonHint = await client.PostAsync($"/api/sessions/{did}/hint", new StringContent("{}", Encoding.UTF8, "application/json"));
Check((int)wonHint.StatusCode == 200, "emberdeep hint on the won run: returns 200");
Check((await ReadJsonAsync(wonHint))["hint"] is null, "emberdeep hint on the won run: hint is null");

// Seeds: optional, but when given it must be a JSON integer in int range. Negative seeds are fine.
foreach (var bad in new[] { "\"abc\"", "1.5", "9999999999", "null", "true" })
{
    var response = await CreateDungeonAsync($$"""{ "boardId": "emberdeep", "seed": {{bad}} }""");
    Check((int)response.StatusCode == 400, $"emberdeep: seed {bad} returns 400");
    CheckError(await ReadJsonAsync(response), "INVALID_REQUEST", $"emberdeep: seed {bad}");
}
var minusA = await ReadJsonAsync(await CreateDungeonAsync("""{ "boardId": "emberdeep", "seed": -5 }"""));
var minusB = await ReadJsonAsync(await CreateDungeonAsync("""{ "boardId": "emberdeep", "seed": -5 }"""));
Check(JsonNode.DeepEquals(minusA["view"], minusB["view"]) && minusA["sessionId"]!.GetValue<string>() != minusB["sessionId"]!.GetValue<string>(),
    "emberdeep: seed -5 twice gives two sessions with equal start views");
var randomRun = await CreateDungeonAsync("""{ "boardId": "emberdeep" }""");
Check((int)randomRun.StatusCode == 201, "emberdeep: create without a seed returns 201");

// Review focus 1: both boards in one database, each read with its own rules.
var refRun = await ReadJsonAsync(await client.PostAsJsonAsync("/api/sessions", new { boardId = "reference" }));
var refId = refRun["sessionId"]!.GetValue<string>();
var dunId = minusA["sessionId"]!.GetValue<string>();
var refGet = await GetSessionAsync(client, refId);
var dunGet = await GetSessionAsync(client, dunId);
Check(refGet["state"]?["movesRemaining"] is not null && refGet["view"] is null, "coexist: reference GET has the treasure-hunt state");
Check(dunGet["view"]?["floor"] is not null && dunGet["state"] is null, "coexist: emberdeep GET has the dungeon view");
var refEast = await ReadJsonAsync(await MoveAsync(client, refId, "east"));
Check(refEast["state"]!["movesRemaining"]!.GetValue<int>() == 5, "coexist: East on the reference session still leaves five moves");
var dunWait = await ActAsync(dunId, """{ "type": "wait" }""");
Check((int)dunWait.StatusCode == 200 && (await ReadJsonAsync(dunWait))["view"]!["turn"]!.GetValue<int>() == 1, "coexist: wait on the emberdeep session is turn 1");
var refAsDungeon = await ActAsync(refId, """{ "type": "wait" }""");
Check((int)refAsDungeon.StatusCode == 400, "coexist: a dungeon action on the reference session is 400, not applied");
var missing = await client.GetAsync("/api/sessions/no-such-session");
Check((int)missing.StatusCode == 404, "emberdeep: unknown session returns 404");

if (Environment.GetEnvironmentVariable("TRAINING_FAILURES") == "1")
{
    lastConfirmed = await GetSessionAsync(client, dunId);
    var request = new HttpRequestMessage(HttpMethod.Post, $"/api/sessions/{dunId}/actions")
    {
        Content = new StringContent("""{ "type": "wait" }""", Encoding.UTF8, "application/json"),
    };
    request.Headers.Add("X-Training-Failure", "after-write");
    var failed = await client.SendAsync(request);
    Check((int)failed.StatusCode == 500, "emberdeep: after-write failure returns 500");
    CheckError(await ReadJsonAsync(failed), "SAVE_FAILED", "emberdeep: after-write failure");
    Check(JsonNode.DeepEquals(lastConfirmed, await GetSessionAsync(client, dunId)), "emberdeep: GET after SAVE_FAILED keeps every confirmed field");
}
Console.WriteLine($"PASS Emberdeep HTTP checks (session {did}, golden seed {goldenSeed})");
// <<< P5 owned: Emberdeep

Console.WriteLine($"PASS HTTP integration tests (session {id})");
return 0;

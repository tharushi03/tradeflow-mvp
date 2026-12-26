using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace TradeFlow.Tests.Postgres;

/// <summary>What one API call returned.</summary>
public sealed record ApiResult(HttpStatusCode Status, JsonElement Json, string Text, Uri? Location)
{
    /// <summary>A top-level field as text ("" for null).</summary>
    public string Field(string name) => Json.GetProperty(name).ValueKind == JsonValueKind.Null
        ? string.Empty
        : Json.GetProperty(name).ToString();

    /// <summary>{"field:reason"} from a 422 response, sorted.</summary>
    public string[] Errors() =>
        Json.GetProperty("detail").EnumerateArray()
            .Select(e => $"{e.GetProperty("loc")[1].GetString()}:{e.GetProperty("type").GetString()}")
            .Order(StringComparer.Ordinal)
            .ToArray();
}

/// <summary>
/// Base for API tests against PostgreSQL: every test starts with empty tables.
/// Put [Collection(PostgresTestGroup.Name)] on each test class, so they run one at a time.
/// </summary>
public abstract class PostgresApiTest
{
    protected PostgresApiTest(PostgresApiFactory factory)
    {
        Factory = factory;
        PostgresApiFactory.ResetData();
    }

    protected PostgresApiFactory Factory { get; }

    protected static Dictionary<string, object?> Trade(string tradeId = "T1001") => new()
    {
        ["trade_id"] = tradeId,
        ["trade_date"] = "2026-11-20",
        ["settlement_date"] = "2026-11-24",
        ["instrument"] = "JKH.N0000",
        ["side"] = "BUY",
        ["quantity"] = 500,
        ["price"] = "195.50",
        ["currency"] = "LKR",
        ["counterparty"] = "ABC Securities",
        ["trader"] = "Nimal",
    };

    protected Task<ApiResult> GetAsync(string path) => SendAsync(HttpMethod.Get, path);

    protected Task<ApiResult> PostAsync(
    string path, object? body = null, string? user = null) =>
    SendAsync(HttpMethod.Post, path, body, user);

    protected Task<ApiResult> PutAsync(
    string path, object body, string? user = null) =>
    SendAsync(HttpMethod.Put, path, body, user);

    protected Task<ApiResult> DeleteAsync(string path) => SendAsync(HttpMethod.Delete, path);

    /// <summary>Create a trade and check it worked.</summary>
    protected async Task<ApiResult> CreateAsync(string tradeId = "T1001")
    {
        var created = await PostAsync("/trades", Trade(tradeId));
        Assert.Equal(HttpStatusCode.Created, created.Status);
        return created;
    }


    private async Task<ApiResult> SendAsync(
        HttpMethod method,
        string path,
        object? body = null,
        string? user = null)
    {
        using var client = Factory.CreateClient();
        using var request = new HttpRequestMessage(
            method, new Uri(path, UriKind.Relative));

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (user is not null)
        {
            request.Headers.Add("X-User", user);
        }

        using var response = await client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        var json = default(JsonElement);

        if (text.Length > 0)
        {
            using var document = JsonDocument.Parse(text);
            json = document.RootElement.Clone();
        }

        return new ApiResult(
            response.StatusCode, json, text,
            response.Headers.Location);
    }

}

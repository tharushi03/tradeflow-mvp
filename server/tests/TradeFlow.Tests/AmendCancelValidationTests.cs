using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace TradeFlow.Tests;

/// <summary>
/// PUT /trades/{id}, POST /trades/{id}/cancel and DELETE (TMS-16), the parts that need no database:
/// a bad amend body is rejected before the trade is looked up, and trades can never be deleted.
/// Finding, amending and cancelling stored trades are tested against PostgreSQL in the API tests.
/// </summary>
public sealed class AmendCancelValidationTests(NoDatabaseApiFactory factory) : IClassFixture<NoDatabaseApiFactory>
{
    private static Dictionary<string, object?> Good() => new()
    {
        ["trade_id"] = "T1001",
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

    [Fact]
    public async Task AmendUsesTheSameRulesAsCreate()
    {
        var trade = Good();
        trade["price"] = 0;
        trade["side"] = "HOLD";
        using var client = factory.CreateClient();

        using var response = await client.PutAsJsonAsync(new Uri("/trades/T1001", UriKind.Relative), trade);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var errors = body.GetProperty("detail").EnumerateArray()
            .Select(e => $"{e.GetProperty("loc")[1].GetString()}:{e.GetProperty("type").GetString()}")
            .Order(StringComparer.Ordinal);
        Assert.Equal(new[] { "price:non_positive_price", "side:invalid_side" }, errors);
    }

    [Fact]
    public async Task AmendBodyMustBeAJsonObject()
    {
        using var client = factory.CreateClient();

        using var response = await client.PutAsJsonAsync(
            new Uri("/trades/T1001", UriKind.Relative), new[] { "not", "a", "trade" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task ThereIsNoDelete()
    {
        using var client = factory.CreateClient();

        using var response = await client.DeleteAsync(new Uri("/trades/T1001", UriKind.Relative));

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }
}

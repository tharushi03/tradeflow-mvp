using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using TradeFlow.Api.Endpoints;

namespace TradeFlow.Tests;

/// <summary>
/// POST /trades (TMS-12): invalid fields return 422 with field-level errors.
/// Every request here is rejected before anything is saved, so no database is needed.
/// Saving, duplicates and the 201 response are tested against PostgreSQL in the API tests.
/// </summary>
public sealed class CreateTradeValidationTests(NoDatabaseApiFactory factory) : IClassFixture<NoDatabaseApiFactory>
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

    private async Task<(HttpStatusCode Status, JsonElement Body)> PostAsync(HttpContent content)
    {
        using var client = factory.CreateClient();
        using var response = await client.PostAsync(new Uri("/trades", UriKind.Relative), content);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (response.StatusCode, body);
    }

    private Task<(HttpStatusCode Status, JsonElement Body)> PostAsync(Dictionary<string, object?> trade) =>
        PostAsync(JsonContent.Create(trade));

    /// <summary>{(field, reason key)} from a 422 response.</summary>
    private static string[] Errors(JsonElement body) =>
        body.GetProperty("detail").EnumerateArray()
            .Select(e => $"{e.GetProperty("loc")[1].GetString()}:{e.GetProperty("type").GetString()}")
            .Order(StringComparer.Ordinal)
            .ToArray();

    [Fact]
    public async Task EachBrokenFieldGetsItsOwnError()
    {
        var trade = Good();
        trade["price"] = 0;
        trade["side"] = "HOLD";

        var (status, body) = await PostAsync(trade);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, status);
        Assert.Equal(new[] { "price:non_positive_price", "side:invalid_side" }, Errors(body));
        Assert.All(body.GetProperty("detail").EnumerateArray(), e =>
        {
            Assert.Equal("body", e.GetProperty("loc")[0].GetString());
            Assert.False(string.IsNullOrWhiteSpace(e.GetProperty("msg").GetString()));
        });
    }

    [Theory]
    [InlineData("trade_id", "", "missing_trade_id")]
    [InlineData("settlement_date", "2026-11-01", "invalid_settlement_date")]
    [InlineData("instrument", "", "missing_instrument")]
    [InlineData("side", "buy", "invalid_side")]
    [InlineData("quantity", -5, "non_positive_quantity")]
    [InlineData("price", "abc", "non_positive_price")]
    [InlineData("currency", "RUPEES", "invalid_currency")]
    [InlineData("counterparty", "  ", "missing_counterparty")]
    [InlineData("trader", null, "missing_trader")]
    public async Task EveryRuleReturnsItsReasonKey(string field, object? value, string reason)
    {
        var trade = Good();
        trade[field] = value;

        var (status, body) = await PostAsync(trade);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, status);
        Assert.Equal(new[] { $"{field}:{reason}" }, Errors(body));
    }

    [Fact]
    public async Task FutureTradeDateIsRejected()
    {
        var trade = Good();
        trade["trade_date"] = DateOnly.FromDateTime(DateTime.Today.AddDays(1)).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        trade["settlement_date"] = null;

        var (status, body) = await PostAsync(trade);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, status);
        Assert.Equal(new[] { "trade_date:invalid_trade_date" }, Errors(body));
    }

    [Fact]
    public async Task MissingFieldsAreReported()
    {
        var trade = Good();
        trade.Remove("trader");
        trade.Remove("currency");

        var (status, body) = await PostAsync(trade);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, status);
        Assert.Equal(new[] { "currency:invalid_currency", "trader:missing_trader" }, Errors(body));
    }

    [Fact]
    public async Task BodyMustBeAJsonObject()
    {
        var (status, body) = await PostAsync(JsonContent.Create(new[] { "not", "a", "trade" }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, status);
        Assert.Equal("model_type", body.GetProperty("detail")[0].GetProperty("type").GetString());
    }

    [Fact]
    public async Task BrokenJsonIsRejected()
    {
        using var content = new StringContent("{\"trade_id\": ", Encoding.UTF8, "application/json");
        var (status, body) = await PostAsync(content);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, status);
        Assert.Equal("json_invalid", body.GetProperty("detail")[0].GetProperty("type").GetString());
    }

    [Fact]
    public async Task AFieldMustBeASingleValue()
    {
        var trade = Good();
        trade["trade_id"] = new[] { "T1", "T2" };

        var (status, body) = await PostAsync(trade);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, status);
        Assert.Equal(new[] { "trade_id:single_value" }, Errors(body));
    }

    [Theory]
    [InlineData("195.500000", "195.5")]
    [InlineData("500.0000", "500")]
    [InlineData("0.123456", "0.123456")]
    [InlineData("2.5000", "2.5")]
    [InlineData("1000000.000000", "1000000")]
    public void MoneyIsSentAsExactTextWithoutPaddingZeros(string stored, string sent) =>
        Assert.Equal(
            sent,
            TradeResponse.ExactNumber(decimal.Parse(stored, System.Globalization.CultureInfo.InvariantCulture)));
}

using System.Net;

namespace TradeFlow.Tests.Postgres;

/// <summary>POST /trades against PostgreSQL (TMS-12): saving, exact numbers and duplicates.</summary>
[Collection(PostgresTestGroup.Name)]
public sealed class CreateTradeApiTests(PostgresApiFactory factory) : PostgresApiTest(factory)
{
    [PostgresFact]
    public async Task CreateReturns201AndTheSavedTrade()
    {
        var created = await PostAsync("/trades", Trade());

        Assert.Equal(HttpStatusCode.Created, created.Status);
        Assert.True(created.Json.GetProperty("id").GetInt64() > 0);
        Assert.Equal("T1001", created.Field("trade_id"));
        Assert.Equal("NEW", created.Field("status"));
        Assert.Equal("195.5", created.Field("price"));
        Assert.Equal("500", created.Field("quantity"));
        Assert.False(string.IsNullOrEmpty(created.Field("created_at")));
        Assert.Equal("/trades/T1001", created.Location?.OriginalString);
        Assert.Equal(1, PostgresApiFactory.CountTrades());
    }

    [PostgresFact]
    public async Task StatusFromTheClientIsIgnored()
    {
        var trade = Trade();
        trade["status"] = "CANCELLED";

        var created = await PostAsync("/trades", trade);

        Assert.Equal("NEW", created.Field("status"));
    }

    [PostgresFact]
    public async Task SettlementDateIsOptional()
    {
        var trade = Trade();
        trade["settlement_date"] = null;

        var created = await PostAsync("/trades", trade);

        Assert.Equal(HttpStatusCode.Created, created.Status);
        Assert.Equal(string.Empty, created.Field("settlement_date"));
    }

    [PostgresFact]
    public async Task ExactDecimalsAreKept()
    {
        var trade = Trade();
        trade["price"] = "0.123456";
        trade["quantity"] = "2.5";

        var created = await PostAsync("/trades", trade);

        Assert.Equal("0.123456", created.Field("price"));
        Assert.Equal("2.5", created.Field("quantity"));
    }

    [PostgresFact]
    public async Task TextIsTrimmed()
    {
        var trade = Trade();
        trade["trader"] = "  Nimal  ";

        var created = await PostAsync("/trades", trade);

        Assert.Equal("Nimal", created.Field("trader"));
    }

    [PostgresFact]
    public async Task ABrokenTradeIsNotSaved()
    {
        var trade = Trade();
        trade["price"] = 0;

        var result = await PostAsync("/trades", trade);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, result.Status);
        Assert.Equal(0, PostgresApiFactory.CountTrades());
    }

    [PostgresFact]
    public async Task DuplicateTradeIdIsRejected()
    {
        await CreateAsync();
        var again = Trade();
        again["price"] = "200";

        var result = await PostAsync("/trades", again);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, result.Status);
        Assert.Equal(new[] { "trade_id:duplicate_trade_id" }, result.Errors());
        Assert.Equal(1, PostgresApiFactory.CountTrades());
    }
}

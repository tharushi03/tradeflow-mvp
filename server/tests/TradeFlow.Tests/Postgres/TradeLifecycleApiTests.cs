using System.Net;

namespace TradeFlow.Tests.Postgres;

/// <summary>
/// GET, PUT and cancel against PostgreSQL (TMS-16).
/// Done when: cancel sets status CANCELLED; nothing is hard-deleted.
/// </summary>
[Collection(PostgresTestGroup.Name)]
public sealed class TradeLifecycleApiTests(PostgresApiFactory factory) : PostgresApiTest(factory)
{
    // ------------------------------------------------------------ GET

    [PostgresFact]
    public async Task GetATrade()
    {
        var created = await CreateAsync();

        var got = await GetAsync("/trades/T1001");

        Assert.Equal(HttpStatusCode.OK, got.Status);
        Assert.Equal(created.Text, got.Text);
    }

    [PostgresFact]
    public async Task GetUnknownTradeIs404()
    {
        var got = await GetAsync("/trades/NOPE");

        Assert.Equal(HttpStatusCode.NotFound, got.Status);
        Assert.Contains("NOPE", got.Field("detail"), StringComparison.Ordinal);
    }

    // ------------------------------------------------------------ PUT (amend)

    [PostgresFact]
    public async Task AmendChangesFieldsAndSetsStatusAmended()
    {
        var created = await CreateAsync();
        var changed = Trade();
        changed["price"] = "200";
        changed["quantity"] = 750;

        var amended = await PutAsync("/trades/T1001", changed);

        Assert.Equal(HttpStatusCode.OK, amended.Status);
        Assert.Equal("AMENDED", amended.Field("status"));
        Assert.Equal("200", amended.Field("price"));
        Assert.Equal("750", amended.Field("quantity"));
        Assert.Equal(created.Field("id"), amended.Field("id"));
        Assert.Equal(created.Field("created_at"), amended.Field("created_at"));
        Assert.True(
            amended.Json.GetProperty("updated_at").GetDateTimeOffset()
            > created.Json.GetProperty("updated_at").GetDateTimeOffset());
        Assert.Equal(1, PostgresApiFactory.CountTrades());
        Assert.Equal("200", (await GetAsync("/trades/T1001")).Field("price"));
    }

    [PostgresFact]
    public async Task AmendUsesTheSameRulesAndChangesNothingWhenRejected()
    {
        await CreateAsync();
        var bad = Trade();
        bad["price"] = 0;
        bad["side"] = "HOLD";

        var result = await PutAsync("/trades/T1001", bad);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, result.Status);
        Assert.Equal(new[] { "price:non_positive_price", "side:invalid_side" }, result.Errors());
        Assert.Equal("NEW", (await GetAsync("/trades/T1001")).Field("status"));
    }

    [PostgresFact]
    public async Task TradeIdCannotBeChanged()
    {
        await CreateAsync();

        var result = await PutAsync("/trades/T1001", Trade("T9999"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, result.Status);
        Assert.Equal(new[] { "trade_id:trade_id_immutable" }, result.Errors());
    }

    [PostgresFact]
    public async Task AmendUnknownTradeIs404() =>
        Assert.Equal(HttpStatusCode.NotFound, (await PutAsync("/trades/NOPE", Trade("NOPE"))).Status);

    [PostgresFact]
    public async Task CancelledTradeCannotBeAmended()
    {
        await CreateAsync();
        await PostAsync("/trades/T1001/cancel");
        var changed = Trade();
        changed["price"] = "200";

        var result = await PutAsync("/trades/T1001", changed);

        Assert.Equal(HttpStatusCode.Conflict, result.Status);
        Assert.Equal("195.5", (await GetAsync("/trades/T1001")).Field("price"));
    }

    // ------------------------------------------------------------ cancel

    [PostgresFact]
    public async Task CancelSetsStatusAndKeepsTheTrade()
    {
        var created = await CreateAsync();

        var cancelled = await PostAsync("/trades/T1001/cancel");

        Assert.Equal(HttpStatusCode.OK, cancelled.Status);
        Assert.Equal("CANCELLED", cancelled.Field("status"));
        Assert.Equal(1, PostgresApiFactory.CountTrades()); // never hard-deleted
        var got = await GetAsync("/trades/T1001");
        Assert.Equal("CANCELLED", got.Field("status"));
        Assert.Equal(created.Field("price"), got.Field("price"));
    }

    [PostgresFact]
    public async Task CancelTwiceIsHarmless()
    {
        await CreateAsync();
        var first = await PostAsync("/trades/T1001/cancel");

        var second = await PostAsync("/trades/T1001/cancel");

        Assert.Equal(HttpStatusCode.OK, second.Status);
        Assert.Equal(first.Text, second.Text); // nothing changed, updated_at included
    }

    [PostgresFact]
    public async Task CancelUnknownTradeIs404() =>
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync("/trades/NOPE/cancel")).Status);

    [PostgresFact]
    public async Task ThereIsNoDelete()
    {
        await CreateAsync();

        var result = await DeleteAsync("/trades/T1001");

        Assert.Equal(HttpStatusCode.MethodNotAllowed, result.Status);
        Assert.Equal(1, PostgresApiFactory.CountTrades());
    }
}

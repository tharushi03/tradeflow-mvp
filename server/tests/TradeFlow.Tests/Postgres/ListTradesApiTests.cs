using System.Globalization;
using System.Net;

namespace TradeFlow.Tests.Postgres;

/// <summary>
/// List trades with search, filtering and pagination (TMS-13).
/// </summary>
[Collection(PostgresTestGroup.Name)]
public sealed class ListTradesApiTests(PostgresApiFactory factory)
    : PostgresApiTest(factory)
{
    [PostgresFact]
    public async Task ListTradesReturnsNewestFirst()
    {
        await SeedTradesAsync();

        var result = await GetAsync("/trades");

        Assert.Equal(HttpStatusCode.OK, result.Status);
        Assert.Equal("3", result.Field("total"));
        Assert.Equal("1", result.Field("page"));
        Assert.Equal("25", result.Field("page_size"));
        Assert.Equal("1", result.Field("pages"));

        Assert.Equal(
            new[] { "T1003", "T1002", "T1001" },
            TradeIds(result));
    }

    [PostgresFact]
    public async Task SearchIsCaseInsensitive()
    {
        await SeedTradesAsync();

        var result = await GetAsync("/trades?q=jkh");

        Assert.Equal(HttpStatusCode.OK, result.Status);
        Assert.Equal(
            new[] { "T1003", "T1001" },
            TradeIds(result));
    }

    [PostgresFact]
    public async Task SearchMatchesTradeId()
    {
        await SeedTradesAsync();

        var result = await GetAsync("/trades?q=t1002");

        Assert.Equal(HttpStatusCode.OK, result.Status);
        Assert.Equal(new[] { "T1002" }, TradeIds(result));
    }

    [PostgresFact]
    public async Task SearchMatchesCounterparty()
    {
        await SeedTradesAsync();

        var result = await GetAsync("/trades?q=abc");

        Assert.Equal(HttpStatusCode.OK, result.Status);
        Assert.Equal(
            new[] { "T1003", "T1002", "T1001" },
            TradeIds(result));
    }

    [PostgresFact]
    public async Task SearchMatchesTrader()
    {
        await SeedTradesAsync();

        var result = await GetAsync("/trades?q=nimal");

        Assert.Equal(HttpStatusCode.OK, result.Status);
        Assert.Equal(
            new[] { "T1003", "T1002", "T1001" },
            TradeIds(result));
    }

    [PostgresFact]
    public async Task FilterBySide()
    {
        await SeedTradesAsync();

        var result = await GetAsync("/trades?side=SELL");

        Assert.Equal(HttpStatusCode.OK, result.Status);
        Assert.Equal(new[] { "T1002" }, TradeIds(result));
    }

    [PostgresFact]
    public async Task FilterByStatus()
    {
        await SeedTradesAsync();

        var result = await GetAsync("/trades?status=CANCELLED");

        Assert.Equal(HttpStatusCode.OK, result.Status);
        Assert.Equal(new[] { "T1003" }, TradeIds(result));
    }

    [PostgresFact]
    public async Task FilterByInstrument()
    {
        await SeedTradesAsync();

        var result = await GetAsync(
            "/trades?instrument=JKH.N0000");

        Assert.Equal(HttpStatusCode.OK, result.Status);
        Assert.Equal(
            new[] { "T1003", "T1001" },
            TradeIds(result));
    }

    [PostgresFact]
    public async Task FilterByDateFrom()
    {
        await SeedTradesAsync();

        var result = await GetAsync(
            "/trades?date_from=2026-11-19");

        Assert.Equal(HttpStatusCode.OK, result.Status);
        Assert.Equal(
            new[] { "T1003", "T1002" },
            TradeIds(result));
    }

    [PostgresFact]
    public async Task FilterByDateTo()
    {
        await SeedTradesAsync();

        var result = await GetAsync(
            "/trades?date_to=2026-11-19");

        Assert.Equal(HttpStatusCode.OK, result.Status);
        Assert.Equal(
            new[] { "T1002", "T1001" },
            TradeIds(result));
    }

    [PostgresFact]
    public async Task CombinedFilters()
    {
        await SeedTradesAsync();

        var result = await GetAsync(
            "/trades?side=BUY&status=NEW");

        Assert.Equal(HttpStatusCode.OK, result.Status);
        Assert.Equal(new[] { "T1001" }, TradeIds(result));
    }

    [PostgresFact]
    public async Task PaginationReturnsRemainingFiveTrades()
    {
        for (var i = 1; i <= 30; i++)
        {
            await CreateAsync(
                "PAGE-" + i.ToString("D2", CultureInfo.InvariantCulture));
        }

        var result = await GetAsync(
            "/trades?page=2&page_size=25");

        Assert.Equal(HttpStatusCode.OK, result.Status);
        Assert.Equal("30", result.Field("total"));
        Assert.Equal("2", result.Field("page"));
        Assert.Equal("25", result.Field("page_size"));
        Assert.Equal("2", result.Field("pages"));

        Assert.Equal(
            new[] { "PAGE-05", "PAGE-04", "PAGE-03", "PAGE-02", "PAGE-01" },
            TradeIds(result));
    }

    [PostgresFact]
    public async Task EmptyResultsReturnZeroPages()
    {
        await SeedTradesAsync();

        var result = await GetAsync("/trades?q=NO-MATCH");

        Assert.Equal(HttpStatusCode.OK, result.Status);
        Assert.Equal("0", result.Field("total"));
        Assert.Equal("0", result.Field("pages"));
        Assert.Empty(TradeIds(result));
    }

    [PostgresFact]
    public async Task EmptyDatabaseReturnsEmptyList()
    {
        var result = await GetAsync("/trades");

        Assert.Equal(HttpStatusCode.OK, result.Status);
        Assert.Equal("0", result.Field("total"));
        Assert.Equal("0", result.Field("pages"));
        Assert.Empty(TradeIds(result));
    }

    [PostgresFact]
    public async Task InvalidDateReturns422()
    {
        var result = await GetAsync(
            "/trades?date_from=2026-13-45");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, result.Status);
        Assert.Equal(
            new[] { "date_from:invalid_date" },
            result.Errors());
    }

    [PostgresFact]
    public async Task InvalidSideReturns422()
    {
        var result = await GetAsync("/trades?side=ABC");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, result.Status);
        Assert.Equal(
            new[] { "side:invalid_side" },
            result.Errors());
    }

    [PostgresFact]
    public async Task InvalidStatusReturns422()
    {
        var result = await GetAsync("/trades?status=ABC");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, result.Status);
        Assert.Equal(
            new[] { "status:invalid_status" },
            result.Errors());
    }

    [PostgresFact]
    public async Task InvalidPageReturns422()
    {
        var result = await GetAsync("/trades?page=0");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, result.Status);
        Assert.Equal(
            new[] { "page:invalid_page" },
            result.Errors());
    }

    [PostgresFact]
    public async Task InvalidPageSizeReturns422()
    {
        var result = await GetAsync("/trades?page_size=101");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, result.Status);
        Assert.Equal(
            new[] { "page_size:invalid_page_size" },
            result.Errors());
    }

    [PostgresFact]
    public async Task NonNumericPageReturns422()
    {
        var result = await GetAsync("/trades?page=abc");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, result.Status);
        Assert.Equal(
            new[] { "page:invalid_page" },
            result.Errors());
    }

    private async Task SeedTradesAsync()
    {
        var first = Trade("T1001");
        first["trade_date"] = "2026-11-18";

        var second = Trade("T1002");
        second["trade_date"] = "2026-11-19";
        second["instrument"] = "COMB.N0000";
        second["side"] = "SELL";

        var third = Trade("T1003");
        third["trade_date"] = "2026-11-20";

        Assert.Equal(
            HttpStatusCode.Created,
            (await PostAsync("/trades", first)).Status);

        Assert.Equal(
            HttpStatusCode.Created,
            (await PostAsync("/trades", second)).Status);

        Assert.Equal(
            HttpStatusCode.Created,
            (await PostAsync("/trades", third)).Status);

        Assert.Equal(
            HttpStatusCode.OK,
            (await PostAsync("/trades/T1003/cancel")).Status);
    }

    private static string[] TradeIds(ApiResult result) =>
        result.Json.GetProperty("items")
            .EnumerateArray()
            .Select(item => item.GetProperty("trade_id").GetString()!)
            .ToArray();
}

using System.Net;
using Npgsql;
using TradeFlow.Api.Imports;
using TradeFlow.Api.Quality;

namespace TradeFlow.Tests.Postgres;

/// <summary>
/// The data quality suite on the whole trades table (TMS-27).
/// AC-27.1: it checks blanks, duplicate trade IDs, out-of-range values and invalid side/status/currency.
/// AC-27.2: a bad row put in on purpose makes the matching check fail.
/// </summary>
[Collection(PostgresTestGroup.Name)]
public sealed class DataQualitySuiteTests(PostgresApiFactory factory) : PostgresApiTest(factory)
{
    private static readonly string[] CheckNames =
    [
        "no_blank_required_fields", "trade_ids_unique", "quantity_and_price_positive",
        "trade_date_not_in_future", "settlement_on_or_after_trade_date", "valid_side_status_currency",
        "import_counts_add_up", "rejected_rows_have_a_reason",
    ];

    // ------------------------------------------------------------ AC-27.1

    [PostgresFact]
    public async Task AnEmptyTablePassesEveryCheck()
    {
        var report = await RunSuiteAsync();

        Assert.True(report.Passed);
        Assert.Equal(0, report.TradesChecked);
        Assert.Equal(CheckNames, report.Checks.Select(c => c.Name));
    }

    [PostgresFact]
    public async Task CleanDataFromTheApiAndAnImportPassesEveryCheck()
    {
        await CreateAsync("T1001");
        await CreateAsync("T1002");
        await ImportSampleAsync();

        var report = await RunSuiteAsync();

        Assert.True(report.Passed);
        Assert.Equal(7, report.TradesChecked); // 2 from the API + 5 valid rows of trades_invalid.csv
        Assert.All(report.Checks, c => Assert.Equal((true, 0), (c.Passed, c.FailingRows)));
    }

    [PostgresFact]
    public async Task TheSuiteCanBeRunFromTheApi()
    {
        await CreateAsync();

        var report = await GetAsync("/data-quality");

        Assert.Equal(HttpStatusCode.OK, report.Status);
        Assert.Equal("True", report.Field("passed"));
        Assert.Equal("1", report.Field("trades_checked"));
        Assert.Equal(CheckNames, report.Json.GetProperty("checks").EnumerateArray().Select(c => c.GetProperty("name").GetString()));
    }

    // ------------------------------------------------------------ AC-27.2

    [PostgresTheory]
    [InlineData("UPDATE trades SET counterparty = '' WHERE trade_id = 'T1001'", "no_blank_required_fields")]
    [InlineData("UPDATE trades SET instrument = '   ' WHERE trade_id = 'T1001'", "no_blank_required_fields")]
    [InlineData("UPDATE trades SET trade_date = '2099-01-01', settlement_date = NULL WHERE trade_id = 'T1001'", "trade_date_not_in_future")]
    [InlineData("UPDATE import_runs SET accepted_count = accepted_count + 1, total_rows = total_rows + 1", "import_counts_add_up")]
    [InlineData("UPDATE rejected_rows SET reason_code = ' ' WHERE id = (SELECT min(id) FROM rejected_rows)", "rejected_rows_have_a_reason")]
    public async Task ABadRowPutInOnPurposeFailsTheMatchingCheck(string breakIt, string failingCheck)
    {
        await CreateAsync("T1001");
        await ImportSampleAsync();
        Execute(breakIt);

        var report = await RunSuiteAsync();

        Assert.False(report.Passed);
        var failed = Assert.Single(report.Checks, c => !c.Passed);
        Assert.Equal(failingCheck, failed.Name);
        Assert.Equal(1, failed.FailingRows);
    }

    [PostgresFact]
    public async Task TheApiReportsAFailedCheck()
    {
        await CreateAsync("T1001");
        Execute("UPDATE trades SET trader = '' WHERE trade_id = 'T1001'");

        var report = await GetAsync("/data-quality");

        Assert.Equal(HttpStatusCode.OK, report.Status);
        Assert.Equal("False", report.Field("passed"));
        var failed = report.Json.GetProperty("checks").EnumerateArray()
            .Single(c => !c.GetProperty("passed").GetBoolean());
        Assert.Equal("no_blank_required_fields", failed.GetProperty("name").GetString());
        Assert.Equal(1, failed.GetProperty("failing_rows").GetInt32());
    }

    /// <summary>
    /// The other rules are database constraints: a bad row cannot even be stored,
    /// so the suite never sees it (DatabaseTests checks each constraint).
    /// </summary>
    [PostgresTheory]
    [InlineData("UPDATE trades SET side = 'HOLD' WHERE trade_id = 'T1001'")]
    [InlineData("UPDATE trades SET currency = 'lkr' WHERE trade_id = 'T1001'")]
    [InlineData("UPDATE trades SET quantity = 0 WHERE trade_id = 'T1001'")]
    [InlineData("UPDATE trades SET settlement_date = '2026-01-01' WHERE trade_id = 'T1001'")]
    [InlineData("UPDATE trades SET trade_id = 'T1001' WHERE trade_id = 'T1002'")]
    public async Task RulesTheDatabaseEnforcesCannotBeBrokenAtAll(string breakIt)
    {
        await CreateAsync("T1001");
        await CreateAsync("T1002");

        Assert.ThrowsAny<PostgresException>(() => Execute(breakIt));
        Assert.True((await RunSuiteAsync()).Passed);
    }

    // ------------------------------------------------------------ helpers

    private static async Task<DataQualityReport> RunSuiteAsync()
    {
        await using var db = PostgresApiFactory.CreateDbContext();
        return await DataQualitySuite.RunAsync(db);
    }

    private static async Task ImportSampleAsync()
    {
        var content = await File.ReadAllBytesAsync(Path.Combine(SampleData.Folder, "trades_invalid.csv"));
        await using var db = PostgresApiFactory.CreateDbContext();
        var result = await new ImportService(db).ImportAsync(content, "trades_invalid.csv", "tester", SampleData.Today);
        Assert.Equal(ImportOutcome.Completed, result.Outcome);
    }

    private static void Execute(string sql)
    {
        using var connection = PostgresApiFactory.Open();
        using var command = new NpgsqlCommand(sql, connection);
        command.ExecuteNonQuery();
    }
}

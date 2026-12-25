using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TradeFlow.Api.Imports;

namespace TradeFlow.Tests.Postgres;

/// <summary>
/// The data quality report of an import (TMS-30, AC-30.1; and AC-27.2: a bad row put in on purpose
/// makes the matching check fail).
/// </summary>
[Collection(PostgresTestGroup.Name)]
public sealed class ImportQualityTests(PostgresApiFactory factory) : PostgresApiTest(factory)
{
    private static readonly string[] CheckNames =
    [
        "counts_add_up", "no_blank_required_fields", "trade_ids_unique", "quantity_and_price_positive",
        "trade_date_not_in_future", "settlement_on_or_after_trade_date", "valid_side_status_currency",
        "rejected_rows_have_a_reason",
    ];

    [PostgresFact]
    public async Task AGoodImportPassesEveryCheck()
    {
        var result = await ImportSampleAsync();

        Assert.NotNull(result.Quality);
        Assert.True(result.Quality.Passed);
        Assert.Equal(CheckNames, result.Quality.Checks.Select(c => c.Name));
        Assert.All(result.Quality.Checks, c => Assert.Equal((true, 0), (c.Passed, c.FailingRows)));
    }

    [PostgresFact]
    public async Task TheReportIsStoredWithTheImportRun()
    {
        var result = await ImportSampleAsync();

        await using var db = PostgresApiFactory.CreateDbContext();
        var run = await db.ImportRuns.SingleAsync();
        Assert.NotNull(run.QualityReport);
        using var stored = JsonDocument.Parse(run.QualityReport);
        Assert.Equal(result.ImportRunId, stored.RootElement.GetProperty("import_run_id").GetInt64());
        Assert.True(stored.RootElement.GetProperty("passed").GetBoolean());
    }

    // ------------------------------------------------------------ GET /imports/{id}/quality

    [PostgresFact]
    public async Task TheReportCanBeOpenedFromTheApi()
    {
        var result = await ImportSampleAsync();

        var report = await GetAsync($"/imports/{result.ImportRunId}/quality");

        Assert.Equal(HttpStatusCode.OK, report.Status);
        Assert.Equal("True", report.Field("passed"));
        var checks = report.Json.GetProperty("checks").EnumerateArray().ToList();
        Assert.Equal(CheckNames, checks.Select(c => c.GetProperty("name").GetString()));
        Assert.All(checks, c => Assert.True(c.GetProperty("passed").GetBoolean()));
    }

    [PostgresFact]
    public async Task UnknownImportIs404()
    {
        var report = await GetAsync("/imports/999/quality");

        Assert.Equal(HttpStatusCode.NotFound, report.Status);
        Assert.Contains("999", report.Field("detail"), StringComparison.Ordinal);
    }

    [PostgresFact]
    public async Task AFailedImportHasNoReport()
    {
        // Passes the rules, but the 40-character instrument does not fit the column: the save fails.
        var tooLong = new string('X', 40);
        var result = await ImportAsync(
            "trade_id,trade_date,settlement_date,instrument,side,quantity,price,currency,counterparty,trader\n" +
            $"T3001,2026-11-21,2026-11-25,{tooLong},BUY,10,1,LKR,XYZ Capital,Kamala\n");
        Assert.Equal(ImportOutcome.Failed, result.Outcome);
        Assert.Null(result.Quality);

        var report = await GetAsync($"/imports/{result.ImportRunId}/quality");

        Assert.Equal(HttpStatusCode.NotFound, report.Status);
    }

    // ------------------------------------------------------------ each check really fails (AC-27.2)

    [PostgresTheory]
    [InlineData("UPDATE trades SET counterparty = '   ' WHERE id = (SELECT min(id) FROM trades)", "no_blank_required_fields")]
    [InlineData("UPDATE trades SET trader = '' WHERE id = (SELECT min(id) FROM trades)", "no_blank_required_fields")]
    [InlineData("UPDATE trades SET trade_date = '2099-01-01', settlement_date = NULL WHERE id = (SELECT min(id) FROM trades)", "trade_date_not_in_future")]
    [InlineData("UPDATE import_runs SET accepted_count = accepted_count + 1, total_rows = total_rows + 1", "counts_add_up")]
    [InlineData("DELETE FROM rejected_rows WHERE id = (SELECT min(id) FROM rejected_rows)", "counts_add_up")]
    [InlineData("UPDATE rejected_rows SET reason_code = '' WHERE id = (SELECT min(id) FROM rejected_rows)", "rejected_rows_have_a_reason")]
    public async Task BadDataPutInOnPurposeFailsTheMatchingCheck(string breakIt, string failingCheck)
    {
        var result = await ImportSampleAsync();
        Execute(breakIt);

        await using var db = PostgresApiFactory.CreateDbContext();
        var report = await ImportQualityCheck.RunAsync(db, result.ImportRunId!.Value);

        Assert.False(report.Passed);
        var failed = Assert.Single(report.Checks, c => !c.Passed);
        Assert.Equal(failingCheck, failed.Name);
        Assert.True(failed.FailingRows > 0);
    }

    // ------------------------------------------------------------ helpers

    private static async Task<ImportResult> ImportSampleAsync()
    {
        var content = await File.ReadAllBytesAsync(Path.Combine(SampleData.Folder, "trades_invalid.csv"));
        await using var db = PostgresApiFactory.CreateDbContext();
        var result = await new ImportService(db).ImportAsync(content, "trades_invalid.csv", "tester", SampleData.Today);
        Assert.Equal(ImportOutcome.Completed, result.Outcome);
        return result;
    }

    private static async Task<ImportResult> ImportAsync(string content)
    {
        await using var db = PostgresApiFactory.CreateDbContext();
        return await new ImportService(db).ImportAsync(
            System.Text.Encoding.UTF8.GetBytes(content), "trades.csv", "tester", SampleData.Today);
    }

    private static void Execute(string sql)
    {
        using var connection = PostgresApiFactory.Open();
        using var command = new NpgsqlCommand(sql, connection);
        command.ExecuteNonQuery();
    }
}

using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TradeFlow.Api.Imports;
using TradeFlow.Core.Validation;
using TradeFlow.Data.Entities;

namespace TradeFlow.Tests.Postgres;

/// <summary>
/// Saving an import against PostgreSQL (TMS-19), test cases TC-19-01 to TC-19-03.
/// Done when: valid rows become trades, bad rows are kept with their reason, and the
/// import summary has the counts; a failed save keeps nothing from the file.
/// </summary>
[Collection(PostgresTestGroup.Name)]
public sealed class ImportServiceTests(PostgresApiFactory factory) : PostgresApiTest(factory)
{
    private const string Header =
        "trade_id,trade_date,settlement_date,instrument,side,quantity,price,currency,counterparty,trader";

    private const string GoodLine1 = "T2001,2026-11-20,2026-11-24,JKH.N0000,BUY,500,195.50,LKR,ABC Securities,Nimal";
    private const string GoodLine2 = "T2002,2026-11-21,2026-11-25,COMB.N0000,SELL,100,98.25,LKR,XYZ Capital,Kamala";
    private const string BadSideLine = "T2003,2026-11-21,2026-11-25,HAYL.N0000,HOLD,10,89.95,LKR,XYZ Capital,Kamala";

    // ------------------------------------------------------------ AC-19.1

    [PostgresFact]
    public async Task SampleFileSavesValidRowsRejectedRowsAndASummary()
    {
        var result = await ImportSampleAsync("trades_invalid.csv");

        Assert.Equal(ImportOutcome.Completed, result.Outcome);
        Assert.Equal((19, 5, 14), (result.Total, result.Accepted, result.Rejected));

        Assert.NotEmpty(result.Reasons);
        Assert.Equal(14, result.Reasons.Values.Sum());

        foreach (var group in result.RejectedRows.GroupBy(r => r.Reason.Key()))
        {
            Assert.Equal(group.Count(), result.Reasons[group.Key]);
        }

        await using var db = PostgresApiFactory.CreateDbContext();
        var run = await db.ImportRuns.SingleAsync();
        Assert.Equal(ImportRunStatus.Completed, run.Status);
        Assert.Equal((19, 5, 14), (run.TotalRows, run.AcceptedCount, run.RejectedCount));
        Assert.Equal("trades_invalid.csv", run.FileName);
        Assert.Equal("CSV", run.FileFormat);
        Assert.Equal("tester", run.ImportedBy);
        Assert.NotNull(run.FinishedAt);

        var trades = await db.Trades.ToListAsync();
        Assert.Equal(5, trades.Count);
        Assert.All(trades, t => Assert.Equal(TradeStatus.New, t.Status));
        Assert.Equal(14, await db.RejectedRows.CountAsync());
    }

    [PostgresFact]
    public async Task RejectedRowsKeepTheirRowNumberReasonAndOriginalValues()
    {
        await ImportSampleAsync("trades_invalid.csv");

        await using var db = PostgresApiFactory.CreateDbContext();
        var saved = await db.RejectedRows.OrderBy(r => r.RowNumber).ToListAsync();

        // The sample file says in its "reason" column why each bad row must fail.
        var expected = SampleData.ReadCsv("trades_invalid.csv")
            .Select(row => row["reason"])
            .OfType<string>()
            .Where(reason => reason.Length > 0)
            .Order(StringComparer.Ordinal);
        Assert.Equal(expected, saved.Select(r => r.ReasonCode).Order(StringComparer.Ordinal));

        Assert.All(saved, row =>
        {
            Assert.True(row.RowNumber > 1); // line 1 is the header
            Assert.False(string.IsNullOrWhiteSpace(row.ReasonDetail));
            using var raw = JsonDocument.Parse(row.RawData);
            Assert.True(raw.RootElement.TryGetProperty("trade_id", out _));
        });
        Assert.Equal(saved.Select(r => r.RowNumber).Distinct().Count(), saved.Count);
    }

    [PostgresFact]
    public async Task JsonFileIsSaved()
    {
        var result = await ImportSampleAsync("trades_valid_20.json");

        Assert.Equal((ImportOutcome.Completed, 20, 0), (result.Outcome, result.Accepted, result.Rejected));
        Assert.Empty(result.Reasons);
        await using var db = PostgresApiFactory.CreateDbContext();
        Assert.Equal("JSON", (await db.ImportRuns.SingleAsync()).FileFormat);
        Assert.Equal(20L, PostgresApiFactory.CountTrades());
    }

    [PostgresFact]
    public async Task ImportedTradesAreStoredLikeApiTrades()
    {
        await ImportAsync($"{Header}\n{GoodLine1}\n");

        await using var db = PostgresApiFactory.CreateDbContext();
        var trade = await db.Trades.SingleAsync();
        Assert.Equal("T2001", trade.TradeId);
        Assert.Equal(new DateOnly(2026, 11, 20), trade.TradeDate);
        Assert.Equal(new DateOnly(2026, 11, 24), trade.SettlementDate);
        Assert.Equal("BUY", trade.Side);
        Assert.Equal(500m, trade.Quantity);
        Assert.Equal(195.50m, trade.Price);
        Assert.Equal("Nimal", trade.Trader);
    }

    [PostgresFact]
    public async Task TradeIdsAlreadyInTheDatabaseAreRejectedAsDuplicates()
    {
        await ImportSampleAsync("trades_valid_20.csv");

        var again = await ImportSampleAsync("trades_valid_20.csv");

        Assert.Equal((0, 20), (again.Accepted, again.Rejected));
        Assert.Single(again.Reasons);
        Assert.Equal(20, again.Reasons["duplicate_trade_id"]);
        Assert.All(again.RejectedRows, r => Assert.Equal("duplicate_trade_id", r.Reason.Key()));
        Assert.Equal(20L, PostgresApiFactory.CountTrades());
    }

    [PostgresFact]
    public async Task ImportSummaryGroupsRejectedRowsByStableReason()
    {
        const string badSide2 =
            "T2004,2026-11-21,2026-11-25,JKH.N0000,HOLD,10,1,LKR,XYZ Capital,Kamala";

        const string badPrice =
            "T2005,2026-11-21,2026-11-25,JKH.N0000,BUY,10,0,LKR,XYZ Capital,Kamala";

        var result = await ImportAsync(
            $"{Header}\n{GoodLine1}\n{BadSideLine}\n{badSide2}\n{badPrice}\n");

        Assert.Equal(ImportOutcome.Completed, result.Outcome);
        Assert.Equal((4, 1, 3), (result.Total, result.Accepted, result.Rejected));

        Assert.Equal(2, result.Reasons.Count);
        Assert.Equal(2, result.Reasons["invalid_side"]);
        Assert.Equal(1, result.Reasons["non_positive_price"]);
        Assert.Equal(result.Rejected, result.Reasons.Values.Sum());
    }


    // ------------------------------------------------------------ AC-19.2

    [PostgresFact]
    public async Task EachImportedTradeRecordsTheImportThatCreatedIt()
    {
        var result = await ImportAsync($"{Header}\n{GoodLine1}\n{GoodLine2}\n");

        await using var db = PostgresApiFactory.CreateDbContext();
        var trades = await db.Trades.ToListAsync();
        Assert.Equal(2, trades.Count);
        Assert.All(trades, t => Assert.Equal(result.ImportRunId, t.ImportRunId));
    }

    // ------------------------------------------------------------ AC-19.3

    [PostgresFact]
    public async Task WhenSavingFailsNothingFromTheFileIsKeptAndTheRunIsFailed()
    {
        // The rules accept a 40-character instrument, but the column holds 32,
        // so the database refuses the row while saving: a real failure halfway through.
        var tooLong = new string('X', 40);
        var brokenForTheDatabase = $"T2004,2026-11-21,2026-11-25,{tooLong},BUY,10,1,LKR,XYZ Capital,Kamala";

        var result = await ImportAsync($"{Header}\n{GoodLine1}\n{BadSideLine}\n{brokenForTheDatabase}\n");

        Assert.Equal(ImportOutcome.Failed, result.Outcome);
        Assert.NotNull(result.Error);
        Assert.Equal((0, 0), (result.Accepted, result.Rejected));
        Assert.Empty(result.Reasons);
        Assert.Empty(result.RejectedRows);
        Assert.Null(result.Quality);

        await using var db = PostgresApiFactory.CreateDbContext();
        Assert.Equal(0, await db.Trades.CountAsync());
        Assert.Equal(0, await db.RejectedRows.CountAsync());
        var run = await db.ImportRuns.SingleAsync();
        Assert.Equal(ImportRunStatus.Failed, run.Status);
        Assert.Equal((3, 0, 0), (run.TotalRows, run.AcceptedCount, run.RejectedCount));
        Assert.NotNull(run.FinishedAt);
    }

    // ------------------------------------------------------------ broken file (AC-14.3)

    [PostgresTheory]
    [InlineData("", "trades.csv", "File is empty")]
    [InlineData("a,b", "trades.xlsx", "Unsupported file type")]
    [InlineData("trade_id,price\nT1,5\n", "trades.csv", "Missing columns")]
    public async Task ABrokenFileSavesNothing(string content, string fileName, string message)
    {
        var result = await ImportAsync(content, fileName);

        Assert.Equal(ImportOutcome.FileRejected, result.Outcome);
        Assert.Contains(message, result.Error, StringComparison.Ordinal);
        Assert.Null(result.ImportRunId);
        Assert.Equal((0, 0, 0), (result.Total, result.Accepted, result.Rejected));
        Assert.Empty(result.Reasons);
        Assert.Empty(result.RejectedRows);
        Assert.Null(result.Quality);

        await using var db = PostgresApiFactory.CreateDbContext();
        Assert.Equal(0, await db.ImportRuns.CountAsync());
        Assert.Equal(0, await db.RejectedRows.CountAsync());
        Assert.Equal(0L, PostgresApiFactory.CountTrades());
    }

    // ------------------------------------------------------------ helpers

    private static async Task<ImportResult> ImportAsync(string content, string fileName = "trades.csv") =>
        await ImportBytesAsync(Encoding.UTF8.GetBytes(content), fileName);

    private static async Task<ImportResult> ImportSampleAsync(string fileName) =>
        await ImportBytesAsync(await File.ReadAllBytesAsync(Path.Combine(SampleData.Folder, fileName)), fileName);

    private static async Task<ImportResult> ImportBytesAsync(byte[] content, string fileName)
    {
        await using var db = PostgresApiFactory.CreateDbContext();
        return await new ImportService(db).ImportAsync(content, fileName, "tester", SampleData.Today);
    }
}

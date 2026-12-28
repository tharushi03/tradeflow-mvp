using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TradeFlow.Api.Endpoints;
using TradeFlow.Core.Import;
using TradeFlow.Core.Validation;
using TradeFlow.Data;
using TradeFlow.Data.Entities;
using CheckedRejectedRow = TradeFlow.Core.Import.RejectedRow;
using RejectedRowEntity = TradeFlow.Data.Entities.RejectedRow;

namespace TradeFlow.Api.Imports;

/// <summary>How an import ended.</summary>
internal enum ImportOutcome
{
    /// <summary>Saved: valid rows are trades, bad rows are in rejected_rows, the run is COMPLETED.</summary>
    Completed,

    /// <summary>The file itself could not be read (empty, wrong type, missing column). Nothing saved.</summary>
    FileRejected,

    /// <summary>Saving failed. No trades or rejected rows were kept; the run is FAILED.</summary>
    Failed,
}

/// <summary>What an import did. <see cref="Error"/> is set when the outcome is not Completed.</summary>
internal sealed record ImportResult(
    ImportOutcome Outcome,
    long? ImportRunId,
    int Total,
    int Accepted,
    int Rejected,
    IReadOnlyList<CheckedRejectedRow> RejectedRows,
    string? Error)
{
    public static ImportResult FileError(string message) => new(ImportOutcome.FileRejected, null, 0, 0, 0, [], message);

    /// <summary>The data quality report (TMS-30). Set only when the outcome is Completed.</summary>
    public ImportQualityReport? Quality { get; init; }

    /// <summary>Rejected row counts grouped by stable reason key.</summary>
    public IReadOnlyDictionary<string, int> Reasons { get; init; } =
    new Dictionary<string, int>(StringComparer.Ordinal);
}

/// <summary>
/// Saves an import (TMS-19): read the file (#14), check every row (#17), then in ONE transaction
/// save the valid rows as trades, the bad rows with their reason, and the import summary.
/// If saving fails, nothing from the file is kept and the import run is marked FAILED (AC-19.3).
/// The upload endpoint (TMS-22) calls this.
/// </summary>
internal sealed class ImportService(TradeFlowDbContext db)
{
    private const int MaxFileNameLength = 255;
    private const int MaxImportedByLength = 64;

    /// <param name="today">Decides "trade date not in the future". Leave null for the real date; tests pass a fixed one.</param>
    public async Task<ImportResult> ImportAsync(
        byte[] content,
        string fileName,
        string importedBy,
        DateOnly? today = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(importedBy);

        // 1. Read the file. A broken file is reported and nothing is saved, not even a run.
        ParsedFile file;
        try
        {
            file = TradeFileReader.Read(content, fileName);
        }
        catch (FileParseException ex)
        {
            return ImportResult.FileError(ex.Message);
        }

        // 2. Check every row. A trade ID already in the database is a duplicate (AC-17.3).
        var existingIds = await ExistingTradeIdsAsync(file, cancellationToken);
        var result = ImportValidator.Validate(file, existingIds, today);

        // 3. Record the run first, so even a failed import leaves a trace.
        var run = new ImportRun
        {
            FileName = Shorten(Path.GetFileName(fileName), MaxFileNameLength),
            FileFormat = file.FileFormat,
            ImportedBy = Shorten(importedBy.Trim(), MaxImportedByLength),
            Status = ImportRunStatus.Running,
            TotalRows = result.Total,
            StartedAt = DateTimeOffset.UtcNow,
        };
        db.ImportRuns.Add(run);
        await db.SaveChangesAsync(cancellationToken);

        // 4. Save the rows and the summary together: all of it, or none of it.
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

            foreach (var row in result.Valid)
            {
                var trade = new Trade { Status = TradeStatus.New, ImportRunId = run.Id };
                TradeEndpoints.ApplyDetails(trade, row.Trade);
                db.Trades.Add(trade);
            }

            foreach (var row in result.Rejected)
            {
                db.RejectedRows.Add(new RejectedRowEntity
                {
                    ImportRunId = run.Id,
                    RowNumber = row.RowNumber,
                    RawData = ToJson(row.Trade),
                    ReasonCode = row.Reason.Key(),
                    ReasonDetail = row.Detail,
                });
            }

            run.Status = ImportRunStatus.Completed;
            run.AcceptedCount = result.Valid.Count;
            run.RejectedCount = result.Rejected.Count;
            run.FinishedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is DbUpdateException or NpgsqlException)
        {
            // The transaction was rolled back when it was disposed. Forget the unsaved rows,
            // then mark the run FAILED in its own small save.
            db.ChangeTracker.Clear();
            await MarkFailedAsync(run.Id, cancellationToken);
            return new ImportResult(
                ImportOutcome.Failed, run.Id, result.Total, 0, 0, [],
                "The import could not be saved, so no rows from this file were imported. Try again.");
        }

        // 5. Check what was stored and keep the report with the run (TMS-30).
        var quality = await ImportQualityCheck.RunAsync(db, run.Id, cancellationToken);
        run.QualityReport = JsonSerializer.Serialize(quality, ImportQualityCheck.JsonOptions);
        await db.SaveChangesAsync(cancellationToken);

        return new ImportResult(
            ImportOutcome.Completed, run.Id, result.Total, result.Valid.Count, result.Rejected.Count,
            result.Rejected, null)
        {
            Quality = quality,
            Reasons = result.CountByReason(),
        };
    }

    private async Task<List<string>> ExistingTradeIdsAsync(ParsedFile file, CancellationToken cancellationToken)
    {
        var ids = file.Rows
            .Select(r => r.Trade.TradeId?.Trim())
            .OfType<string>()
            .Where(id => id.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        return await db.Trades
            .Where(t => ids.Contains(t.TradeId))
            .Select(t => t.TradeId)
            .ToListAsync(cancellationToken);
    }

    private async Task MarkFailedAsync(long runId, CancellationToken cancellationToken)
    {
        var run = await db.ImportRuns.SingleAsync(r => r.Id == runId, cancellationToken);
        run.Status = ImportRunStatus.Failed;
        run.AcceptedCount = 0;
        run.RejectedCount = 0;
        run.FinishedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The row exactly as it arrived, for rejected_rows.raw_data (jsonb).</summary>
    private static string ToJson(RawTrade trade) => JsonSerializer.Serialize(new Dictionary<string, string?>
    {
        ["trade_id"] = trade.TradeId,
        ["trade_date"] = trade.TradeDate,
        ["settlement_date"] = trade.SettlementDate,
        ["instrument"] = trade.Instrument,
        ["side"] = trade.Side,
        ["quantity"] = trade.Quantity,
        ["price"] = trade.Price,
        ["currency"] = trade.Currency,
        ["counterparty"] = trade.Counterparty,
        ["trader"] = trade.Trader,
        ["status"] = trade.Status,
    });

    private static string Shorten(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}

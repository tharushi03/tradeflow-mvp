using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TradeFlow.Data;

namespace TradeFlow.Api.Imports;

/// <summary>One data quality check and how it went. <see cref="FailingRows"/> is 0 when it passed.</summary>
internal sealed record QualityCheckResult(string Name, string Description, bool Passed, int FailingRows);

/// <summary>The data quality report of one import (TMS-30): every check, passed or failed.</summary>
internal sealed record ImportQualityReport(
    long ImportRunId,
    DateTimeOffset CheckedAt,
    bool Passed,
    IReadOnlyList<QualityCheckResult> Checks);

/// <summary>
/// Data quality checks on what one import stored (TMS-30). They run on the saved rows, after the
/// import has committed, so they prove what is really in the database, not what the code meant
/// to write. Some rules are also enforced by database constraints; their checks prove that.
/// Each check is one SQL count of the rows that break it: 0 means passed.
/// </summary>
internal static class ImportQualityCheck
{
    /// <summary>How the report is stored in import_runs.quality_report and returned by the API.</summary>
    public static JsonSerializerOptions JsonOptions { get; } = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public static async Task<ImportQualityReport> RunAsync(
        TradeFlowDbContext db, long importRunId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);

        var checks = new List<QualityCheckResult>
        {
            await CheckAsync(db,
                "counts_add_up",
                "Accepted + rejected = rows read, and both match the rows actually stored",
                $$"""
                SELECT count(*)::int AS "Value" FROM import_runs r
                WHERE r.id = {{importRunId}}
                  AND (r.total_rows <> r.accepted_count + r.rejected_count
                       OR r.accepted_count <> (SELECT count(*) FROM trades t WHERE t.import_run_id = r.id)
                       OR r.rejected_count <> (SELECT count(*) FROM rejected_rows x WHERE x.import_run_id = r.id))
                """, cancellationToken),
            await CheckAsync(db,
                "no_blank_required_fields",
                "No stored trade has a blank trade ID, instrument, counterparty or trader",
                $$"""
                SELECT count(*)::int AS "Value" FROM trades t
                WHERE t.import_run_id = {{importRunId}}
                  AND (btrim(t.trade_id) = '' OR btrim(t.instrument) = ''
                       OR btrim(t.counterparty) = '' OR btrim(t.trader) = '')
                """, cancellationToken),
            await CheckAsync(db,
                "trade_ids_unique",
                "No stored trade shares its trade ID with another trade",
                $$"""
                SELECT count(*)::int AS "Value" FROM trades t
                WHERE t.import_run_id = {{importRunId}}
                  AND EXISTS (SELECT 1 FROM trades o WHERE o.trade_id = t.trade_id AND o.id <> t.id)
                """, cancellationToken),
            await CheckAsync(db,
                "quantity_and_price_positive",
                "Every stored quantity and price is greater than 0",
                $$"""
                SELECT count(*)::int AS "Value" FROM trades t
                WHERE t.import_run_id = {{importRunId}} AND (t.quantity <= 0 OR t.price <= 0)
                """, cancellationToken),
            await CheckAsync(db,
                "trade_date_not_in_future",
                "No stored trade date is after the day of the import",
                $$"""
                SELECT count(*)::int AS "Value" FROM trades t
                JOIN import_runs r ON r.id = t.import_run_id
                WHERE t.import_run_id = {{importRunId}} AND t.trade_date > r.started_at::date + 1
                """, cancellationToken),
            await CheckAsync(db,
                "settlement_on_or_after_trade_date",
                "No stored settlement date is before its trade date",
                $$"""
                SELECT count(*)::int AS "Value" FROM trades t
                WHERE t.import_run_id = {{importRunId}} AND t.settlement_date < t.trade_date
                """, cancellationToken),
            await CheckAsync(db,
                "valid_side_status_currency",
                "Side is BUY or SELL, status is NEW, AMENDED or CANCELLED, currency is 3 capital letters",
                $$"""
                SELECT count(*)::int AS "Value" FROM trades t
                WHERE t.import_run_id = {{importRunId}}
                  AND (t.side NOT IN ('BUY', 'SELL')
                       OR t.status NOT IN ('NEW', 'AMENDED', 'CANCELLED')
                       OR t.currency !~ '^[A-Z]{3}$')
                """, cancellationToken),
            await CheckAsync(db,
                "rejected_rows_have_a_reason",
                "Every rejected row is stored with its reason key",
                $$"""
                SELECT count(*)::int AS "Value" FROM rejected_rows x
                WHERE x.import_run_id = {{importRunId}} AND btrim(x.reason_code) = ''
                """, cancellationToken),
        };

        return new ImportQualityReport(importRunId, DateTimeOffset.UtcNow, checks.TrueForAll(c => c.Passed), checks);
    }

    /// <summary>Run one check: an SQL count of the rows that break it (0 means passed). Also used by the table-wide suite.</summary>
    internal static async Task<QualityCheckResult> CheckAsync(
        TradeFlowDbContext db, string name, string description, FormattableString sql, CancellationToken cancellationToken)
    {
        var failing = await db.Database.SqlQuery<int>(sql).SingleAsync(cancellationToken);
        return new QualityCheckResult(name, description, failing == 0, failing);
    }
}

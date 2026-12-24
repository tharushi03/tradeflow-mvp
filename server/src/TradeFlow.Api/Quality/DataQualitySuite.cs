using Microsoft.EntityFrameworkCore;
using TradeFlow.Api.Imports;
using TradeFlow.Data;

namespace TradeFlow.Api.Quality;

/// <summary>The result of the table-wide data quality suite (TMS-27): every check, passed or failed.</summary>
internal sealed record DataQualityReport(
    DateTimeOffset CheckedAt,
    int TradesChecked,
    bool Passed,
    IReadOnlyList<QualityCheckResult> Checks);

/// <summary>
/// Data quality suite on the whole trades table (TMS-27). Where the import report (TMS-30) checks
/// what one import stored, this checks everything stored, however it got there: the API, imports,
/// amendments. It is the C# replacement for the planned Great Expectations suite (ADR-004).
///
/// Some rules are also database constraints (side, currency, positive numbers, settlement date,
/// unique trade ID), so the database refuses such a row before it is stored; their checks prove
/// the constraints still hold. The other checks catch what the database cannot.
/// </summary>
internal static class DataQualitySuite
{
    public static async Task<DataQualityReport> RunAsync(TradeFlowDbContext db, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);

        var checks = new List<QualityCheckResult>
        {
            await ImportQualityCheck.CheckAsync(db,
                "no_blank_required_fields",
                "No trade has a blank trade ID, instrument, counterparty or trader",
                $$"""
                SELECT count(*)::int AS "Value" FROM trades t
                WHERE btrim(t.trade_id) = '' OR btrim(t.instrument) = ''
                   OR btrim(t.counterparty) = '' OR btrim(t.trader) = ''
                """, cancellationToken),
            await ImportQualityCheck.CheckAsync(db,
                "trade_ids_unique",
                "No two trades share a trade ID",
                $$"""
                SELECT count(*)::int AS "Value" FROM trades t
                WHERE t.trade_id IN (SELECT trade_id FROM trades GROUP BY trade_id HAVING count(*) > 1)
                """, cancellationToken),
            await ImportQualityCheck.CheckAsync(db,
                "quantity_and_price_positive",
                "Every quantity and price is greater than 0",
                $$"""
                SELECT count(*)::int AS "Value" FROM trades t WHERE t.quantity <= 0 OR t.price <= 0
                """, cancellationToken),
            await ImportQualityCheck.CheckAsync(db,
                "trade_date_not_in_future",
                "No trade date is in the future",
                $$"""
                SELECT count(*)::int AS "Value" FROM trades t WHERE t.trade_date > current_date + 1
                """, cancellationToken),
            await ImportQualityCheck.CheckAsync(db,
                "settlement_on_or_after_trade_date",
                "No settlement date is before its trade date",
                $$"""
                SELECT count(*)::int AS "Value" FROM trades t WHERE t.settlement_date < t.trade_date
                """, cancellationToken),
            await ImportQualityCheck.CheckAsync(db,
                "valid_side_status_currency",
                "Side is BUY or SELL, status is NEW, AMENDED or CANCELLED, currency is 3 capital letters",
                $$"""
                SELECT count(*)::int AS "Value" FROM trades t
                WHERE t.side NOT IN ('BUY', 'SELL')
                   OR t.status NOT IN ('NEW', 'AMENDED', 'CANCELLED')
                   OR t.currency !~ '^[A-Z]{3}$'
                """, cancellationToken),
            await ImportQualityCheck.CheckAsync(db,
                "import_counts_add_up",
                "For every completed import, accepted and rejected counts match the rows stored",
                $$"""
                SELECT count(*)::int AS "Value" FROM import_runs r
                WHERE r.status = 'COMPLETED'
                  AND (r.total_rows <> r.accepted_count + r.rejected_count
                       OR r.accepted_count <> (SELECT count(*) FROM trades t WHERE t.import_run_id = r.id)
                       OR r.rejected_count <> (SELECT count(*) FROM rejected_rows x WHERE x.import_run_id = r.id))
                """, cancellationToken),
            await ImportQualityCheck.CheckAsync(db,
                "rejected_rows_have_a_reason",
                "Every rejected row is stored with its reason key",
                $$"""
                SELECT count(*)::int AS "Value" FROM rejected_rows x WHERE btrim(x.reason_code) = ''
                """, cancellationToken),
        };

        var tradesChecked = await db.Trades.CountAsync(cancellationToken);
        return new DataQualityReport(DateTimeOffset.UtcNow, tradesChecked, checks.TrueForAll(c => c.Passed), checks);
    }
}

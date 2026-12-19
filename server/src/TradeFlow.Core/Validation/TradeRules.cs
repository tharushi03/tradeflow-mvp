using System.Globalization;

namespace TradeFlow.Core.Validation;

/// <summary>
/// The trade validation rules, written once (ADR-002). Used by the API (trade form),
/// the import pipeline (uploaded files) and the tests.
///
/// Rules are strict on purpose and match the database constraints:
/// side is exactly BUY or SELL; currency is exactly three capital letters;
/// dates are YYYY-MM-DD and settlement_date is optional; quantity and price are numbers
/// greater than 0 (a non-number counts as not positive).
/// Uniqueness of trade_id needs more than one row, so it is a separate method.
/// </summary>
public static class TradeRules
{
    private static readonly string[] Sides = ["BUY", "SELL"];

    /// <summary>
    /// Every rule a single trade breaks, in field order. Empty means valid.
    /// <paramref name="today"/> decides "not in the future"; pass it in tests.
    /// </summary>
    public static IReadOnlyList<RejectReason> Validate(RawTrade trade, DateOnly? today = null)
    {
        ArgumentNullException.ThrowIfNull(trade);
        var day = today ?? DateOnly.FromDateTime(DateTime.Today);
        var reasons = new List<RejectReason>();

        if (IsBlank(trade.TradeId))
        {
            reasons.Add(RejectReason.MissingTradeId);
        }

        var tradeDate = ParseDate(trade.TradeDate);
        if (tradeDate is null || tradeDate > day)
        {
            reasons.Add(RejectReason.InvalidTradeDate);
        }

        if (!IsBlank(trade.SettlementDate))
        {
            var settle = ParseDate(trade.SettlementDate);
            if (settle is null || (tradeDate is not null && settle < tradeDate))
            {
                reasons.Add(RejectReason.InvalidSettlementDate);
            }
        }

        if (IsBlank(trade.Instrument))
        {
            reasons.Add(RejectReason.MissingInstrument);
        }

        if (!Sides.Contains(Clean(trade.Side), StringComparer.Ordinal))
        {
            reasons.Add(RejectReason.InvalidSide);
        }

        if (ParsePositiveDecimal(trade.Quantity) is null)
        {
            reasons.Add(RejectReason.NonPositiveQuantity);
        }

        if (ParsePositiveDecimal(trade.Price) is null)
        {
            reasons.Add(RejectReason.NonPositivePrice);
        }

        if (!IsCurrencyCode(Clean(trade.Currency)))
        {
            reasons.Add(RejectReason.InvalidCurrency);
        }

        if (IsBlank(trade.Counterparty))
        {
            reasons.Add(RejectReason.MissingCounterparty);
        }

        if (IsBlank(trade.Trader))
        {
            reasons.Add(RejectReason.MissingTrader);
        }

        return reasons;
    }

    /// <summary>
    /// Positions (from 0) of trades whose trade_id was already seen. The first copy is
    /// kept; every later copy is a duplicate. <paramref name="existingIds"/> are IDs
    /// already in the database. Blank IDs are left to the missing_trade_id rule.
    /// </summary>
    public static IReadOnlyList<int> DuplicateTradeIds(
        IEnumerable<RawTrade> trades, IEnumerable<string>? existingIds = null)
    {
        ArgumentNullException.ThrowIfNull(trades);
        var seen = new HashSet<string>(
            (existingIds ?? []).Select(Clean), StringComparer.Ordinal);
        var duplicates = new List<int>();
        var position = 0;
        foreach (var trade in trades)
        {
            var id = Clean(trade.TradeId);
            if (id.Length > 0 && !seen.Add(id))
            {
                duplicates.Add(position);
            }

            position++;
        }

        return duplicates;
    }

    /// <summary>A strict YYYY-MM-DD date, or null.</summary>
    public static DateOnly? ParseDate(string? value) =>
        DateOnly.TryParseExact(
            Clean(value), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None,
            out var date)
            ? date
            : null;

    /// <summary>A number greater than 0 ("500", "195.50", "1e3"), or null.</summary>
    public static decimal? ParsePositiveDecimal(string? value) =>
        decimal.TryParse(
            Clean(value), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
        && number > 0
            ? number
            : null;

    private static string Clean(string? value) => value?.Trim() ?? string.Empty;

    private static bool IsBlank(string? value) => Clean(value).Length == 0;

    private static bool IsCurrencyCode(string value) =>
        value.Length == 3 && value.All(c => c is >= 'A' and <= 'Z');
}

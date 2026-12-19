using System.Globalization;
using TradeFlow.Data.Entities;

namespace TradeFlow.Api.Endpoints;

/// <summary>What the API sends back for a trade (snake_case JSON, like the Python API).</summary>
internal sealed record TradeResponse(
    long Id,
    string TradeId,
    string TradeDate,
    string? SettlementDate,
    string Instrument,
    string Side,
    string Quantity,
    string Price,
    string Currency,
    string Counterparty,
    string Trader,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static TradeResponse From(Trade trade)
    {
        ArgumentNullException.ThrowIfNull(trade);
        return new TradeResponse(
            trade.Id,
            trade.TradeId,
            FormatDate(trade.TradeDate),
            trade.SettlementDate is { } settle ? FormatDate(settle) : null,
            trade.Instrument,
            trade.Side,
            ExactNumber(trade.Quantity),
            ExactNumber(trade.Price),
            trade.Currency,
            trade.Counterparty,
            trade.Trader,
            trade.Status,
            trade.CreatedAt,
            trade.UpdatedAt);
    }

    private static string FormatDate(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Money as exact text without padding zeros: 195.500000 -> "195.5", 500.0000 -> "500".</summary>
    internal static string ExactNumber(decimal value) =>
        (value / 1.000000000000000000000000000000000m).ToString(CultureInfo.InvariantCulture);
}

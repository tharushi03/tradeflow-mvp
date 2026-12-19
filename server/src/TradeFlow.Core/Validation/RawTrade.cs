namespace TradeFlow.Core.Validation;

/// <summary>
/// A trade exactly as it arrived: every value is text, or null when missing.
/// Both inputs end up here: a row of an imported file, and an API request body
/// (numbers are passed as their JSON text). The rules then decide what is valid.
/// </summary>
public sealed record RawTrade(
    string? TradeId,
    string? TradeDate,
    string? SettlementDate,
    string? Instrument,
    string? Side,
    string? Quantity,
    string? Price,
    string? Currency,
    string? Counterparty,
    string? Trader,
    string? Status = null)
{
    /// <summary>The field names used in files, the API and the database.</summary>
    public static IReadOnlyList<string> RequiredFields { get; } =
    [
        "trade_id", "trade_date", "settlement_date", "instrument", "side",
        "quantity", "price", "currency", "counterparty", "trader",
    ];

    /// <summary>Build from snake_case field names; unknown keys are ignored.</summary>
    public static RawTrade FromFields(IReadOnlyDictionary<string, string?> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        string? Get(string name) => fields.TryGetValue(name, out var value) ? value : null;
        return new RawTrade(
            Get("trade_id"), Get("trade_date"), Get("settlement_date"), Get("instrument"),
            Get("side"), Get("quantity"), Get("price"), Get("currency"),
            Get("counterparty"), Get("trader"), Get("status"));
    }
}

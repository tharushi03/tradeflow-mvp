namespace TradeFlow.Core.Validation;

/// <summary>
/// Why a trade was rejected (ADR-003). The <see cref="RejectReasons.Key"/> string
/// (e.g. "non_positive_price") is stored in rejected_rows.reason_code, returned by the
/// API and asserted by tests, so it must never change. The message is only for people.
/// Adding, renaming or removing a reason changes three components: it needs two approvals.
/// </summary>
public enum RejectReason
{
    MissingTradeId,
    DuplicateTradeId,
    InvalidTradeDate,
    InvalidSettlementDate,
    MissingInstrument,
    InvalidSide,
    NonPositiveQuantity,
    NonPositivePrice,
    InvalidCurrency,
    MissingCounterparty,
    MissingTrader,
}

public static class RejectReasons
{
    /// <summary>Every reason, in field order.</summary>
    public static IReadOnlyList<RejectReason> All { get; } = Enum.GetValues<RejectReason>();

    /// <summary>The stable machine-readable key, e.g. "invalid_side".</summary>
    public static string Key(this RejectReason reason) => reason switch
    {
        RejectReason.MissingTradeId => "missing_trade_id",
        RejectReason.DuplicateTradeId => "duplicate_trade_id",
        RejectReason.InvalidTradeDate => "invalid_trade_date",
        RejectReason.InvalidSettlementDate => "invalid_settlement_date",
        RejectReason.MissingInstrument => "missing_instrument",
        RejectReason.InvalidSide => "invalid_side",
        RejectReason.NonPositiveQuantity => "non_positive_quantity",
        RejectReason.NonPositivePrice => "non_positive_price",
        RejectReason.InvalidCurrency => "invalid_currency",
        RejectReason.MissingCounterparty => "missing_counterparty",
        RejectReason.MissingTrader => "missing_trader",
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, null),
    };

    /// <summary>Readable text for people (import page, API errors).</summary>
    public static string Message(this RejectReason reason) => reason switch
    {
        RejectReason.MissingTradeId => "Trade ID is required.",
        RejectReason.DuplicateTradeId => "This trade ID already exists.",
        RejectReason.InvalidTradeDate =>
            "Trade date must be a valid date (YYYY-MM-DD), not in the future.",
        RejectReason.InvalidSettlementDate =>
            "Settlement date must be a valid date on or after the trade date.",
        RejectReason.MissingInstrument => "Instrument is required.",
        RejectReason.InvalidSide => "Side must be BUY or SELL.",
        RejectReason.NonPositiveQuantity => "Quantity must be a number greater than 0.",
        RejectReason.NonPositivePrice => "Price must be a number greater than 0.",
        RejectReason.InvalidCurrency => "Currency must be a 3-letter code such as LKR or USD.",
        RejectReason.MissingCounterparty => "Counterparty is required.",
        RejectReason.MissingTrader => "Trader is required.",
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, null),
    };

    /// <summary>The trade field the reason belongs to, for field-level API errors.</summary>
    public static string Field(this RejectReason reason) => reason switch
    {
        RejectReason.MissingTradeId or RejectReason.DuplicateTradeId => "trade_id",
        RejectReason.InvalidTradeDate => "trade_date",
        RejectReason.InvalidSettlementDate => "settlement_date",
        RejectReason.MissingInstrument => "instrument",
        RejectReason.InvalidSide => "side",
        RejectReason.NonPositiveQuantity => "quantity",
        RejectReason.NonPositivePrice => "price",
        RejectReason.InvalidCurrency => "currency",
        RejectReason.MissingCounterparty => "counterparty",
        RejectReason.MissingTrader => "trader",
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, null),
    };
}

namespace TradeFlow.Data.Entities;

/// <summary>
/// One trade. Cancelled trades stay with Status = CANCELLED; nothing is ever deleted.
/// "trade_date not in the future" is checked by the rules (TradeFlow.Core), because a
/// PostgreSQL CHECK constraint cannot use now().
/// </summary>
public class Trade
{
    public long Id { get; set; }

    /// <summary>The business ID, e.g. T1001. Unique.</summary>
    public string TradeId { get; set; } = string.Empty;

    public DateOnly TradeDate { get; set; }

    public DateOnly? SettlementDate { get; set; }

    public string Instrument { get; set; } = string.Empty;

    /// <summary>BUY or SELL.</summary>
    public string Side { get; set; } = string.Empty;

    public decimal Quantity { get; set; }

    public decimal Price { get; set; }

    /// <summary>Three capital letters, e.g. LKR.</summary>
    public string Currency { get; set; } = string.Empty;

    public string Counterparty { get; set; } = string.Empty;

    public string Trader { get; set; } = string.Empty;

    /// <summary>NEW, AMENDED or CANCELLED.</summary>
    public string Status { get; set; } = TradeStatus.New;

    /// <summary>The import that created this trade, if any.</summary>
    public long? ImportRunId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>The allowed values of <see cref="Trade.Status"/>.</summary>
public static class TradeStatus
{
    public const string New = "NEW";
    public const string Amended = "AMENDED";
    public const string Cancelled = "CANCELLED";
}

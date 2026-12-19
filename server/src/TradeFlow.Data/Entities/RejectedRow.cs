namespace TradeFlow.Data.Entities;

/// <summary>
/// One rejected input row and the rule that rejected it. ReasonCode is a reject-reason
/// key from TradeFlow.Core (ADR-003), e.g. duplicate_trade_id or non_positive_price.
/// </summary>
public class RejectedRow
{
    public long Id { get; set; }

    public long ImportRunId { get; set; }

    /// <summary>Line in the CSV (header = 1), or position in the JSON list (from 1).</summary>
    public int RowNumber { get; set; }

    /// <summary>The row exactly as it arrived, as a JSON object (jsonb).</summary>
    public string RawData { get; set; } = "{}";

    public string ReasonCode { get; set; } = string.Empty;

    public string? ReasonDetail { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

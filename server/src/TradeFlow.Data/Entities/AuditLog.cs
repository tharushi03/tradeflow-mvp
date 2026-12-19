namespace TradeFlow.Data.Entities;

/// <summary>One change to a trade: who changed what, when, from which values to which.</summary>
public class AuditLog
{
    public long Id { get; set; }

    /// <summary>The trade's internal Id (not its business TradeId).</summary>
    public long TradeId { get; set; }

    /// <summary>CREATE, AMEND, CANCEL or IMPORT.</summary>
    public string Action { get; set; } = string.Empty;

    public string ChangedBy { get; set; } = string.Empty;

    public DateTimeOffset ChangedAt { get; set; }

    /// <summary>Values before the change, as a JSON object (jsonb).</summary>
    public string? OldValues { get; set; }

    /// <summary>Values after the change, as a JSON object (jsonb).</summary>
    public string? NewValues { get; set; }
}


using System.Text.Json;
using TradeFlow.Data;
using TradeFlow.Data.Entities;

namespace TradeFlow.Api.Endpoints;

/// <summary>
/// Prepares audit records for trade changes.
/// The calling endpoint controls database persistence
/// and transaction boundaries.
/// </summary>
internal static class AuditTrail
{
    public const string Create = "CREATE";
    public const string Amend = "AMEND";
    public const string Cancel = "CANCEL";
    public const string Import = "IMPORT";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public static string Snapshot(Trade trade)
    {
        return JsonSerializer.Serialize(
            TradeResponse.From(trade), JsonOptions);
    }

    public static void Add(
        TradeFlowDbContext db,
        Trade trade,
        string action,
        string changedBy,
        string? oldValues)
    {
        db.AuditLog.Add(new AuditLog
        {
            TradeId = trade.Id,
            Action = action,
            ChangedBy = changedBy,
            ChangedAt = DateTimeOffset.UtcNow,
            OldValues = oldValues,
            NewValues = Snapshot(trade)
        });
    }
}
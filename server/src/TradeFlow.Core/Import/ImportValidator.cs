using TradeFlow.Core.Validation;

namespace TradeFlow.Core.Import;

/// <summary>One input row that broke at least one rule.</summary>
public sealed record RejectedRow(int RowNumber, RawTrade Trade, IReadOnlyList<RejectReason> Reasons)
{
    /// <summary>The main reason: the first rule broken, in field order. Stored as reason_code.</summary>
    public RejectReason Reason => Reasons[0];

    /// <summary>Readable text for every rule broken. Stored as reason_detail.</summary>
    public string Detail => string.Join(" ", Reasons.Select(r => r.Message()));
}

/// <summary>The rows of one import, split into the ones to save and the ones to reject.</summary>
public sealed record ImportValidationResult(IReadOnlyList<RawRow> Valid, IReadOnlyList<RejectedRow> Rejected)
{
    public int Total => Valid.Count + Rejected.Count;

    /// <summary>How many rows were rejected for each main reason, for the import summary.</summary>
    public IReadOnlyDictionary<string, int> CountByReason() =>
        Rejected
            .GroupBy(r => r.Reason.Key(), StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
}

/// <summary>
/// Row validation for imports (TMS-17).
///
/// Takes the rows the file reader produced (#14), checks each one with the shared rules
/// (<see cref="TradeRules"/>, ADR-002) and splits them into valid and rejected rows.
/// Every rejected row keeps its row number and reason keys (ADR-003), so the import page
/// can show exactly which line failed and why. Saving the result is #19.
///
/// Duplicates: the first time a trade_id appears is kept and every later copy is rejected
/// as duplicate_trade_id. An ID already in the database (existingIds) is a duplicate the
/// first time too.
/// </summary>
public static class ImportValidator
{
    /// <summary>Split rows into valid and rejected. Rows keep their original order.</summary>
    public static ImportValidationResult Validate(
        IReadOnlyList<RawRow> rows, IEnumerable<string>? existingIds = null, DateOnly? today = null)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var duplicates = TradeRules.DuplicateTradeIds(rows.Select(r => r.Trade), existingIds).ToHashSet();
        var valid = new List<RawRow>();
        var rejected = new List<RejectedRow>();
        for (var position = 0; position < rows.Count; position++)
        {
            var row = rows[position];
            var reasons = TradeRules.Validate(row.Trade, today).ToList();
            if (duplicates.Contains(position))
            {
                reasons.Add(RejectReason.DuplicateTradeId);
            }

            if (reasons.Count > 0)
            {
                rejected.Add(new RejectedRow(row.RowNumber, row.Trade, reasons));
            }
            else
            {
                valid.Add(row);
            }
        }

        return new ImportValidationResult(valid, rejected);
    }

    /// <summary>Validate every row of a file the reader has already parsed.</summary>
    public static ImportValidationResult Validate(
        ParsedFile file, IEnumerable<string>? existingIds = null, DateOnly? today = null)
    {
        ArgumentNullException.ThrowIfNull(file);
        return Validate(file.Rows, existingIds, today);
    }
}

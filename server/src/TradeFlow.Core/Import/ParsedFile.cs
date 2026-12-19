using TradeFlow.Core.Validation;

namespace TradeFlow.Core.Import;

/// <summary>
/// One row of a file. <see cref="RowNumber"/> points back to the file so a rejected row
/// can be found: CSV = line number (the header is line 1), JSON = position in the list (from 1).
/// </summary>
public sealed record RawRow(int RowNumber, RawTrade Trade);

/// <summary>A file that was read successfully. Values are not checked yet (that is #17).</summary>
public sealed record ParsedFile(
    string FileName,
    string FileFormat,
    IReadOnlyList<RawRow> Rows,
    IReadOnlyList<string> IgnoredColumns)
{
    public int Count => Rows.Count;
}

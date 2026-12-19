using System.Globalization;
using System.Text;
using System.Text.Json;
using TradeFlow.Core.Validation;

namespace TradeFlow.Core.Import;

/// <summary>
/// Reads uploaded trade files (CSV or JSON) into raw rows (TMS-14).
///
/// This step only READS a file; it does not decide whether a trade is valid (that is #17):
/// - A problem with the FILE (empty, wrong type, broken JSON, missing columns, a CSV line
///   with the wrong number of values) throws <see cref="FileParseException"/> with a clear
///   message, and nothing is imported.
/// - A problem with a ROW's values (blank instrument, price "abc", side "HOLD") is passed
///   through untouched, so the validator can reject that one row and keep the rest.
///
/// Every value comes out as trimmed text, exactly as written (JSON numbers keep their
/// original digits; null and missing become "").
/// </summary>
public static class TradeFileReader
{
    /// <summary>50 MB: well above the 100k-row test file (~9 MB).</summary>
    public const long MaxFileBytes = 50L * 1024 * 1024;

    private static readonly string[] KnownFields = [.. RawTrade.RequiredFields, "status"];

    private static readonly UTF8Encoding StrictUtf8 = new(
        encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Read a trade file from disk.</summary>
    public static ParsedFile ReadPath(string path)
    {
        var name = Path.GetFileName(path);
        if (!File.Exists(path))
        {
            throw new FileParseException($"File not found: {name}");
        }

        return Read(File.ReadAllBytes(path), name);
    }

    /// <summary>Read an uploaded trade file. The extension of the file name decides the format.</summary>
    public static ParsedFile Read(byte[] content, string fileName, long maxBytes = MaxFileBytes)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(fileName);
        var format = DetectFormat(fileName);
        if (content.LongLength > maxBytes)
        {
            throw new FileParseException(string.Create(
                CultureInfo.InvariantCulture,
                $"File is too large ({content.LongLength / 1_048_576.0:0.0} MB). " +
                $"The limit is {maxBytes / 1_048_576} MB."));
        }

        var text = Decode(content);
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new FileParseException("File is empty.");
        }

        var (rows, ignored) = format == "CSV" ? ParseCsv(text) : ParseJson(text);
        if (rows.Count == 0)
        {
            throw new FileParseException("File has no trade rows.");
        }

        return new ParsedFile(fileName, format, rows, ignored);
    }

    // ------------------------------------------------------------------ helpers

    private static string DetectFormat(string fileName)
    {
        var suffix = Path.GetExtension(fileName).ToUpperInvariant();
        return suffix switch
        {
            ".CSV" => "CSV",
            ".JSON" => "JSON",
            _ => throw new FileParseException(
                $"Unsupported file type ({(suffix.Length > 0 ? suffix.ToLowerInvariant() : "no extension")}). " +
                "Upload a .csv or .json file."),
        };
    }

    private static string Decode(byte[] content)
    {
        // Skip the byte-order mark Excel adds to CSV exports.
        var start = content.Length >= 3 && content[0] == 0xEF && content[1] == 0xBB && content[2] == 0xBF
            ? 3
            : 0;
        try
        {
            return StrictUtf8.GetString(content, start, content.Length - start);
        }
        catch (DecoderFallbackException ex)
        {
            throw new FileParseException(
                $"File is not UTF-8 text (bad byte at position {start + Math.Max(ex.Index, 0)}). " +
                "Save it as UTF-8 and upload again.",
                ex);
        }
    }

    private static string NormaliseName(string name) => name.Trim().ToLowerInvariant();

    /// <summary>Throws if a required column is missing. Returns unknown columns (ignored).</summary>
    private static List<string> CheckColumns(IReadOnlyCollection<string> columns)
    {
        var missing = RawTrade.RequiredFields.Where(f => !columns.Contains(f)).ToList();
        if (missing.Count > 0)
        {
            throw new FileParseException(
                $"Missing column{(missing.Count > 1 ? "s" : "")}: {string.Join(", ", missing)}");
        }

        return columns.Where(c => !KnownFields.Contains(c)).ToList();
    }

    private static RawTrade ToTrade(Dictionary<string, string> record) =>
        RawTrade.FromFields(KnownFields.ToDictionary(
            f => f,
            f => (string?)(record.TryGetValue(f, out var value) ? value.Trim() : string.Empty)));

    // ------------------------------------------------------------------ CSV

    private static (List<RawRow> Rows, List<string> Ignored) ParseCsv(string text)
    {
        using var records = CsvRecords(text).GetEnumerator();
        if (!records.MoveNext())
        {
            throw new FileParseException("File is empty.");
        }

        var columns = records.Current.Values.Select(NormaliseName).ToList();
        var duplicates = columns
            .Where(c => c.Length > 0)
            .GroupBy(c => c, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .Order(StringComparer.Ordinal)
            .ToList();
        if (duplicates.Count > 0)
        {
            throw new FileParseException($"Duplicate column in header: {string.Join(", ", duplicates)}");
        }

        var ignored = CheckColumns(columns);
        var rows = new List<RawRow>();
        while (records.MoveNext())
        {
            var (line, values) = records.Current;
            if (values.All(string.IsNullOrWhiteSpace))
            {
                continue; // skip blank lines
            }

            if (values.Count != columns.Count)
            {
                throw new FileParseException(
                    $"Line {line} has {values.Count} values, but the header has {columns.Count} columns.");
            }

            var record = new Dictionary<string, string>(StringComparer.Ordinal);
            for (var i = 0; i < columns.Count; i++)
            {
                record[columns[i]] = values[i];
            }

            rows.Add(new RawRow(line, ToTrade(record)));
        }

        return (rows, ignored);
    }

    /// <summary>
    /// RFC 4180 records: commas, "quoted" values, "" for a quote, line breaks inside quotes.
    /// Line is the physical line the record ends on (the header is line 1).
    /// </summary>
    private static IEnumerable<(int Line, List<string> Values)> CsvRecords(string text)
    {
        var values = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var line = 1;
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"')
                {
                    field.Append('"');
                    i += 2;
                    continue;
                }

                if (c == '"')
                {
                    inQuotes = false;
                }
                else
                {
                    if (c == '\n')
                    {
                        line++;
                    }

                    field.Append(c);
                }

                i++;
                continue;
            }

            switch (c)
            {
                case '"' when field.Length == 0:
                    inQuotes = true;
                    break;
                case ',':
                    values.Add(field.ToString());
                    field.Clear();
                    break;
                case '\r' or '\n':
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                    }

                    values.Add(field.ToString());
                    field.Clear();
                    yield return (line, values.Count == 1 && values[0].Length == 0 ? [] : values);
                    values = [];
                    line++;
                    break;
                default:
                    field.Append(c);
                    break;
            }

            i++;
        }

        if (inQuotes)
        {
            throw new FileParseException($"Could not read CSV line {line}: a quoted value is never closed.");
        }

        if (field.Length > 0 || values.Count > 0)
        {
            values.Add(field.ToString());
            yield return (line, values);
        }
    }

    // ------------------------------------------------------------------ JSON

    private static (List<RawRow> Rows, List<string> Ignored) ParseJson(string text)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(text);
        }
        catch (JsonException ex)
        {
            throw new FileParseException(
                $"Invalid JSON at line {(ex.LineNumber ?? 0) + 1}, column {(ex.BytePositionInLine ?? 0) + 1}.",
                ex);
        }

        using (document)
        {
            // Accept either a list of trades or {"trades": [...]}
            var payload = document.RootElement;
            if (payload.ValueKind == JsonValueKind.Object && payload.TryGetProperty("trades", out var trades))
            {
                payload = trades;
            }

            if (payload.ValueKind != JsonValueKind.Array)
            {
                throw new FileParseException("JSON must be a list of trades, or an object with a \"trades\" list.");
            }

            var rows = new List<RawRow>();
            var seenColumns = new List<string>();
            var index = 0;
            foreach (var item in payload.EnumerateArray())
            {
                index++;
                if (item.ValueKind != JsonValueKind.Object)
                {
                    throw new FileParseException($"Trade {index} is not a JSON object.");
                }

                var record = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var property in item.EnumerateObject())
                {
                    var key = NormaliseName(property.Name);
                    if (!seenColumns.Contains(key))
                    {
                        seenColumns.Add(key);
                    }

                    var value = property.Value;
                    if (KnownFields.Contains(key)
                        && value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                    {
                        throw new FileParseException($"Trade {index}: field {key} must be a single value.");
                    }

                    record[key] = value.ValueKind switch
                    {
                        JsonValueKind.String => value.GetString() ?? string.Empty,
                        JsonValueKind.Null => string.Empty,
                        _ => value.GetRawText(), // numbers keep their digits: 195.50 stays "195.50"
                    };
                }

                // A key missing from one trade is a row problem (the validator rejects it).
                rows.Add(new RawRow(index, ToTrade(record)));
            }

            var ignored = rows.Count > 0 ? CheckColumns(seenColumns) : [];
            return (rows, ignored);
        }
    }
}

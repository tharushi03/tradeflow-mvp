using TradeFlow.Core.Validation;

namespace TradeFlow.Tests;

/// <summary>Reads the files in the repo's sample-data/ folder (made by the #9 generator).</summary>
internal static class SampleData
{
    /// <summary>The generator's AS_OF date: valid sample trades are on or before it.</summary>
    public static readonly DateOnly Today = new(2026, 12, 1);

    private static readonly Lazy<string> FolderPath = new(FindFolder);

    /// <summary>Found on first use, so tests that read no files never depend on it.</summary>
    public static string Folder => FolderPath.Value;

    /// <summary>Rows of a sample CSV as field name → value (the files have no quoted commas).</summary>
    public static IReadOnlyList<Dictionary<string, string?>> ReadCsv(string fileName)
    {
        var lines = File.ReadAllLines(Path.Combine(Folder, fileName))
            .Where(line => line.Length > 0)
            .ToList();
        var header = lines[0].Split(',');
        return lines.Skip(1)
            .Select(line => header
                .Zip(line.Split(','))
                .ToDictionary(pair => pair.First, pair => (string?)pair.Second))
            .ToList();
    }

    public static IReadOnlyList<RawTrade> ReadTrades(string fileName) =>
        ReadCsv(fileName).Select(RawTrade.FromFields).ToList();

    private static string FindFolder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "sample-data");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("sample-data/ not found above the test folder.");
    }
}

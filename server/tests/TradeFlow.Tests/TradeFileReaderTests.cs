using System.Globalization;
using System.Text;
using TradeFlow.Core.Import;

namespace TradeFlow.Tests;

/// <summary>Reading CSV and JSON trade files (TMS-14): both formats load; a broken file gives a clear error.</summary>
public sealed class TradeFileReaderTests
{
    private const string Header =
        "trade_id,trade_date,settlement_date,instrument,side,quantity,price,currency,counterparty,trader";

    private const string GoodLine =
        "T1,2026-11-20,2026-11-24,JKH.N0000,BUY,500,195.50,LKR,ABC Securities,Nimal";

    private const string HeaderWithoutTrader =
        "trade_id,trade_date,settlement_date,instrument,side,quantity,price,currency,counterparty";

    private const string GoodLineWithoutTrader =
        "T1,2026-11-20,2026-11-24,JKH.N0000,BUY,500,195.50,LKR,ABC Securities";

    private const string GoodJsonFields =
        "\"trade_id\": \"T1\", \"trade_date\": \"2026-11-20\", \"settlement_date\": \"2026-11-24\", " +
        "\"instrument\": \"JKH.N0000\", \"side\": \"BUY\", \"currency\": \"LKR\", " +
        "\"counterparty\": \"ABC Securities\"";

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    private static byte[] CsvBytes(params string[] lines) => Bytes(string.Join('\n', lines) + "\n");

    private static string SamplePath(string fileName) => Path.Combine(SampleData.Folder, fileName);

    // ------------------------------------------------------------ both formats load

    [Fact]
    public void SampleCsvLoads()
    {
        var parsed = TradeFileReader.ReadPath(SamplePath("trades_valid_20.csv"));
        Assert.Equal("CSV", parsed.FileFormat);
        Assert.Equal(20, parsed.Count);
        Assert.Equal(2, parsed.Rows[0].RowNumber); // the header is line 1
        Assert.Equal("T000001", parsed.Rows[0].Trade.TradeId);
    }

    [Fact]
    public void SampleJsonLoadsAndMatchesCsv()
    {
        var csv = TradeFileReader.ReadPath(SamplePath("trades_valid_20.csv")).Rows;
        var json = TradeFileReader.ReadPath(SamplePath("trades_valid_20.json"));
        Assert.Equal("JSON", json.FileFormat);
        Assert.Equal(20, json.Count);
        for (var i = 0; i < csv.Count; i++)
        {
            Assert.Equal(csv[i].Trade.TradeId, json.Rows[i].Trade.TradeId);
            Assert.Equal(csv[i].Trade.Quantity, json.Rows[i].Trade.Quantity);
            Assert.Equal(
                decimal.Parse(csv[i].Trade.Price!, CultureInfo.InvariantCulture),
                decimal.Parse(json.Rows[i].Trade.Price!, CultureInfo.InvariantCulture));
        }
    }

    [Fact]
    public void ThousandRowFileLoads() =>
        Assert.Equal(1_000, TradeFileReader.ReadPath(SamplePath("trades_valid_1k.csv")).Count);

    [Fact]
    public void InvalidRowsArePassedThroughNotRejected()
    {
        // Bad VALUES are the validator's job (#17): the reader keeps every row.
        var parsed = TradeFileReader.ReadPath(SamplePath("trades_invalid.csv"));
        Assert.Equal(19, parsed.Count); // 5 valid + 14 known-bad rows
        Assert.Contains("reason", parsed.IgnoredColumns);
        Assert.Contains("HOLD", parsed.Rows.Select(r => r.Trade.Side));
        Assert.Contains(string.Empty, parsed.Rows.Select(r => r.Trade.Instrument));
    }

    [Fact]
    public void StatusIsOptionalAndExtraColumnsAreIgnored()
    {
        var parsed = TradeFileReader.Read(CsvBytes(Header + ",notes", GoodLine + ",hello"), "t.csv");
        Assert.Equal(string.Empty, parsed.Rows[0].Trade.Status);
        Assert.Equal(new[] { "notes" }, parsed.IgnoredColumns);
    }

    [Fact]
    public void HeaderCaseSpacesAndExcelBomAreHandled()
    {
        var header = "\uFEFF" + string.Join(',', Header.Split(',').Select(f => $" {f.ToUpperInvariant()} "));
        var parsed = TradeFileReader.Read(CsvBytes(header, GoodLine), "export.CSV");
        Assert.Equal("T1", parsed.Rows[0].Trade.TradeId);
    }

    [Fact]
    public void QuotedCommasAndBlankLines()
    {
        const string line = "T2,2026-11-20,2026-11-24,JKH.N0000,SELL,10,1.5,LKR,\"Smith, Jones & Co\",Ruwan";
        var parsed = TradeFileReader.Read(CsvBytes(Header, GoodLine, "", line), "t.csv");
        Assert.Equal(2, parsed.Count);
        Assert.Equal("Smith, Jones & Co", parsed.Rows[1].Trade.Counterparty);
        Assert.Equal(4, parsed.Rows[1].RowNumber); // blank line 3 skipped, numbering kept
    }

    [Fact]
    public void WindowsLineEndingsWork()
    {
        var parsed = TradeFileReader.Read(Bytes(Header + "\r\n" + GoodLine + "\r\n"), "t.csv");
        Assert.Equal("Nimal", parsed.Rows[0].Trade.Trader);
    }

    [Fact]
    public void JsonKeepsNumberDigitsAndTurnsNullIntoBlank()
    {
        var json = "{\"trades\": [{" + GoodJsonFields + ", \"price\": 195.50, \"quantity\": 500, \"trader\": null}]}";
        var trade = TradeFileReader.Read(Bytes(json), "t.json").Rows[0].Trade;
        Assert.Equal("195.50", trade.Price);
        Assert.Equal("500", trade.Quantity);
        Assert.Equal(string.Empty, trade.Trader);
    }

    [Fact]
    public void JsonTradeMissingAKeyIsARowProblem()
    {
        var full = "{" + GoodJsonFields + ", \"price\": 1, \"quantity\": 1, \"trader\": \"Nimal\"}";
        var partial = "{" + GoodJsonFields + ", \"price\": 1, \"quantity\": 1}";
        var parsed = TradeFileReader.Read(Bytes("[" + full + "," + partial + "]"), "t.json");
        Assert.Equal(string.Empty, parsed.Rows[1].Trade.Trader);
    }

    // ------------------------------------------------- a broken file gives a clear error

    [Theory]
    [InlineData("", "t.csv", "File is empty")]
    [InlineData("  \n\n ", "t.json", "File is empty")]
    [InlineData("a,b", "trades.xlsx", "Unsupported file type (.xlsx)")]
    [InlineData("a,b", "trades", "Unsupported file type (no extension)")]
    [InlineData(Header + "\n", "t.csv", "no trade rows")]
    [InlineData("[]", "t.json", "no trade rows")]
    [InlineData(HeaderWithoutTrader + "\n" + GoodLineWithoutTrader + "\n", "t.csv", "Missing column: trader")]
    [InlineData("trade_id,price\nT1,5\n", "t.csv", "Missing columns: trade_date")]
    [InlineData(Header + ",price\n" + GoodLine + ",1\n", "t.csv", "Duplicate column in header: price")]
    [InlineData(Header + "\n" + GoodLine + ",extra\n", "t.csv", "Line 2 has 11 values")]
    [InlineData(Header + "\nT1,2026-11-20\n", "t.csv", "Line 2 has 2 values")]
    [InlineData(Header + "\n\"T1,2026-11-20\n", "t.csv", "never closed")]
    [InlineData("[{\"trade_id\": \"T1\",}]", "t.json", "Invalid JSON at line 1")]
    [InlineData("{\"trade\": []}", "t.json", "must be a list of trades")]
    [InlineData("[\"T1\"]", "t.json", "Trade 1 is not a JSON object")]
    [InlineData("[{\"trade_id\": \"T1\"}]", "t.json", "Missing columns: trade_date")]
    [InlineData("[{\"trade_id\": [\"T1\", \"T2\"]}]", "t.json", "field trade_id must be a single value")]
    public void BrokenFilesGiveClearErrors(string content, string fileName, string message)
    {
        var error = Assert.Throws<FileParseException>(() => TradeFileReader.Read(Bytes(content), fileName));
        Assert.Contains(message, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void NonUtf8FileIsRejected()
    {
        var error = Assert.Throws<FileParseException>(
            () => TradeFileReader.Read([0xFF, 0xFE, 0x00, 0x62], "t.csv"));
        Assert.Contains("not UTF-8", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingPath()
    {
        var error = Assert.Throws<FileParseException>(() => TradeFileReader.ReadPath(SamplePath("nope.csv")));
        Assert.Equal("File not found: nope.csv", error.Message);
    }

    [Fact]
    public void FileTooLarge()
    {
        var error = Assert.Throws<FileParseException>(
            () => TradeFileReader.Read(CsvBytes(Header, GoodLine), "t.csv", maxBytes: 10));
        Assert.Contains("too large", error.Message, StringComparison.Ordinal);
    }
}

using TradeFlow.Core.Import;
using TradeFlow.Core.Validation;

namespace TradeFlow.Tests;

/// <summary>Import row validation (TMS-17): every rule is enforced; each reject has a reason.</summary>
public sealed class ImportValidatorTests
{
    private static readonly DateOnly Today = SampleData.Today;

    private static readonly RawTrade Good = new(
        TradeId: "T1",
        TradeDate: "2026-11-20",
        SettlementDate: "2026-11-24",
        Instrument: "JKH.N0000",
        Side: "BUY",
        Quantity: "500",
        Price: "195.50",
        Currency: "LKR",
        Counterparty: "ABC Securities",
        Trader: "Nimal",
        Status: "");

    private static RawRow Row(int number, RawTrade trade) => new(number, trade);

    private static ImportValidationResult ValidateSample(string fileName) =>
        ImportValidator.Validate(
            TradeFileReader.ReadPath(Path.Combine(SampleData.Folder, fileName)), today: Today);

    // ------------------------------------------------------------ the sample files

    [Fact]
    public void InvalidSampleFileSplitsFiveValidAndFourteenRejected()
    {
        var result = ValidateSample("trades_invalid.csv");
        Assert.Equal(19, result.Total);
        Assert.Equal(5, result.Valid.Count);
        Assert.Equal(14, result.Rejected.Count);
    }

    [Fact]
    public void EveryRejectedRowHasTheExpectedReason()
    {
        // The sample file's own `reason` column says which rule each row must break.
        var expected = SampleData.ReadCsv("trades_invalid.csv")
            .Select((r, i) => (Line: i + 2, Reason: r["reason"] ?? string.Empty))
            .ToDictionary(x => x.Line, x => x.Reason);

        var result = ValidateSample("trades_invalid.csv");
        foreach (var rejected in result.Rejected)
        {
            Assert.Equal(new[] { expected[rejected.RowNumber] }, rejected.Reasons.Select(r => r.Key()));
        }

        foreach (var valid in result.Valid)
        {
            Assert.Equal(string.Empty, expected[valid.RowNumber]);
        }
    }

    [Fact]
    public void AllTenRulesAreEnforcedByTheSampleFile()
    {
        var seen = ValidateSample("trades_invalid.csv").Rejected.Select(r => r.Reason.Key()).ToHashSet();
        Assert.Equal(
            new[]
            {
                "duplicate_trade_id", "invalid_currency", "invalid_settlement_date", "invalid_side",
                "invalid_trade_date", "missing_counterparty", "missing_instrument", "missing_trader",
                "non_positive_price", "non_positive_quantity",
            },
            seen.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("trades_valid_20.csv")]
    [InlineData("trades_valid_20.json")]
    [InlineData("trades_valid_1k.csv")]
    public void ValidFilesHaveNoRejects(string fileName) => Assert.Empty(ValidateSample(fileName).Rejected);

    // ------------------------------------------------------------ behaviour

    [Fact]
    public void RowNumbersAndOrderAreKept()
    {
        var rows = new[]
        {
            Row(2, Good with { TradeId = "A" }),
            Row(3, Good with { TradeId = "B", Side = "HOLD" }),
            Row(4, Good with { TradeId = "C" }),
        };
        var result = ImportValidator.Validate(rows, today: Today);
        Assert.Equal(new[] { 2, 4 }, result.Valid.Select(r => r.RowNumber));
        Assert.Equal(3, result.Rejected[0].RowNumber);
        Assert.Equal("HOLD", result.Rejected[0].Trade.Side);
    }

    [Fact]
    public void DuplicateKeepsTheFirstCopy()
    {
        var result = ImportValidator.Validate([Row(2, Good), Row(3, Good), Row(4, Good)], today: Today);
        Assert.Equal(new[] { 2 }, result.Valid.Select(r => r.RowNumber));
        Assert.Equal(
            new[] { RejectReason.DuplicateTradeId, RejectReason.DuplicateTradeId },
            result.Rejected.Select(r => r.Reason));
    }

    [Fact]
    public void IdsAlreadyInTheDatabaseAreDuplicates()
    {
        var rows = new[] { Row(2, Good with { TradeId = "OLD" }), Row(3, Good with { TradeId = "NEW" }) };
        var result = ImportValidator.Validate(rows, ["OLD"], Today);
        Assert.Equal(new[] { 3 }, result.Valid.Select(r => r.RowNumber));
        Assert.Equal(RejectReason.DuplicateTradeId, result.Rejected[0].Reason);
    }

    [Fact]
    public void ARowBreakingSeveralRulesListsThemAll()
    {
        var rows = new[] { Row(2, Good with { Side = "X", Price = "0" }), Row(3, Good) };
        var rejected = ImportValidator.Validate(rows, today: Today).Rejected;

        Assert.Equal(new[] { RejectReason.InvalidSide, RejectReason.NonPositivePrice }, rejected[0].Reasons);
        Assert.Equal(RejectReason.InvalidSide, rejected[0].Reason); // main reason: first in field order
        Assert.Contains("BUY or SELL", rejected[0].Detail, StringComparison.Ordinal);
        Assert.Contains("Price", rejected[0].Detail, StringComparison.Ordinal);
        // The second row repeats T1, which first appeared in the bad row.
        Assert.Equal(new[] { RejectReason.DuplicateTradeId }, rejected[1].Reasons);
    }

    [Fact]
    public void CountByReasonForTheImportSummary()
    {
        var rows = new[]
        {
            Row(2, Good with { TradeId = "A", Side = "X" }),
            Row(3, Good with { TradeId = "B", Side = "Y" }),
            Row(4, Good with { TradeId = "C" }),
        };
        var counts = ImportValidator.Validate(rows, today: Today).CountByReason();
        Assert.Equal(new[] { "invalid_side" }, counts.Keys);
        Assert.Equal(2, counts["invalid_side"]);
    }

    [Fact]
    public void EmptyInput()
    {
        var result = ImportValidator.Validate(Array.Empty<RawRow>(), today: Today);
        Assert.Equal(0, result.Total);
        Assert.Empty(result.Valid);
        Assert.Empty(result.Rejected);
    }
}

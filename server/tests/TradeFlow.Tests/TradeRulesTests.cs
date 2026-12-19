using TradeFlow.Core.Validation;

namespace TradeFlow.Tests;

/// <summary>The shared validation rules (ADR-002) and reject reasons (ADR-003).</summary>
public sealed class TradeRulesTests
{
    private static readonly DateOnly Today = SampleData.Today;

    private static readonly RawTrade Good = new(
        TradeId: "T1001",
        TradeDate: "2026-11-20",
        SettlementDate: "2026-11-24",
        Instrument: "JKH.N0000",
        Side: "BUY",
        Quantity: "500",
        Price: "195.50",
        Currency: "LKR",
        Counterparty: "ABC Securities",
        Trader: "Nimal");

    private static string[] Keys(IEnumerable<RejectReason> reasons) =>
        reasons.Select(r => r.Key()).ToArray();

    /// <summary>The good trade with one field replaced (null means "missing").</summary>
    private static RawTrade With(string field, string? value) => field switch
    {
        "trade_id" => Good with { TradeId = value },
        "trade_date" => Good with { TradeDate = value, SettlementDate = null },
        "settlement_date" => Good with { SettlementDate = value },
        "instrument" => Good with { Instrument = value },
        "side" => Good with { Side = value },
        "quantity" => Good with { Quantity = value },
        "price" => Good with { Price = value },
        "currency" => Good with { Currency = value },
        "counterparty" => Good with { Counterparty = value },
        "trader" => Good with { Trader = value },
        _ => throw new ArgumentException(field, nameof(field)),
    };

    // ------------------------------------------------------------ reason keys

    [Fact]
    public void EveryReasonHasAKeyAMessageAndAField()
    {
        foreach (var reason in RejectReasons.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(reason.Key()));
            Assert.False(string.IsNullOrWhiteSpace(reason.Message()));
            Assert.False(string.IsNullOrWhiteSpace(reason.Field()));
        }
    }

    [Fact]
    public void ReasonKeysAreTheStableStringsFromAdr003()
    {
        Assert.Equal(
            new[]
            {
                "missing_trade_id", "duplicate_trade_id", "invalid_trade_date",
                "invalid_settlement_date", "missing_instrument", "invalid_side",
                "non_positive_quantity", "non_positive_price", "invalid_currency",
                "missing_counterparty", "missing_trader",
            },
            Keys(RejectReasons.All));
    }

    // ------------------------------------------------------------ each rule

    [Fact]
    public void GoodTradePasses() => Assert.Empty(TradeRules.Validate(Good, Today));

    [Theory]
    [InlineData("trade_id", "", "missing_trade_id")]
    [InlineData("trade_id", "   ", "missing_trade_id")]
    [InlineData("trade_date", "", "invalid_trade_date")]
    [InlineData("trade_date", "2026-12-02", "invalid_trade_date")]
    [InlineData("trade_date", "20/11/2026", "invalid_trade_date")]
    [InlineData("trade_date", "2026-02-30", "invalid_trade_date")]
    [InlineData("settlement_date", "2026-11-19", "invalid_settlement_date")]
    [InlineData("settlement_date", "soon", "invalid_settlement_date")]
    [InlineData("instrument", "", "missing_instrument")]
    [InlineData("side", "HOLD", "invalid_side")]
    [InlineData("side", "buy", "invalid_side")]
    [InlineData("quantity", "0", "non_positive_quantity")]
    [InlineData("quantity", "-100", "non_positive_quantity")]
    [InlineData("quantity", "abc", "non_positive_quantity")]
    [InlineData("quantity", "NaN", "non_positive_quantity")]
    [InlineData("price", "0", "non_positive_price")]
    [InlineData("price", "-5.25", "non_positive_price")]
    [InlineData("price", "Infinity", "non_positive_price")]
    [InlineData("currency", "lkr", "invalid_currency")]
    [InlineData("currency", "RUPEES", "invalid_currency")]
    [InlineData("currency", "LK", "invalid_currency")]
    [InlineData("counterparty", "", "missing_counterparty")]
    [InlineData("trader", null, "missing_trader")]
    public void EachRuleReportsItsReason(string field, string? value, string reason) =>
        Assert.Equal(new[] { reason }, Keys(TradeRules.Validate(With(field, value), Today)));

    [Theory]
    [InlineData("trade_date", "2026-12-01")] // today is allowed
    [InlineData("settlement_date", "2026-11-20")] // same day as the trade date
    [InlineData("settlement_date", "")] // optional
    [InlineData("settlement_date", null)]
    [InlineData("quantity", "0.0001")]
    [InlineData("price", " 195.50 ")]
    [InlineData("quantity", "1e3")]
    public void BoundariesThatAreValid(string field, string? value) =>
        Assert.Empty(TradeRules.Validate(With(field, value), Today));

    [Fact]
    public void AllBrokenRulesAreReportedInFieldOrder()
    {
        var bad = Good with { TradeId = "", Side = "X", Price = "0", Trader = "" };
        Assert.Equal(
            new[] { "missing_trade_id", "invalid_side", "non_positive_price", "missing_trader" },
            Keys(TradeRules.Validate(bad, Today)));
    }

    [Fact]
    public void DefaultTodayRejectsFarFuture()
    {
        var future = Good with { TradeDate = "2099-01-15", SettlementDate = null };
        Assert.Equal(new[] { "invalid_trade_date" }, Keys(TradeRules.Validate(future)));
    }

    // ------------------------------------------------------------ duplicates

    private static RawTrade Id(string id) => Good with { TradeId = id };

    [Fact]
    public void DuplicatesKeepTheFirstCopy() =>
        Assert.Equal(
            new[] { 2, 3 },
            TradeRules.DuplicateTradeIds([Id("A"), Id("B"), Id("A"), Id(" A ")]));

    [Fact]
    public void DuplicatesAgainstExistingDatabaseIds() =>
        Assert.Equal(new[] { 1 }, TradeRules.DuplicateTradeIds([Id("A"), Id("C")], ["C"]));

    [Fact]
    public void BlankIdsAreNotCountedAsDuplicates() =>
        Assert.Empty(TradeRules.DuplicateTradeIds([Id(""), Id("")]));

    // ------------------------------------------------------------ the sample files

    [Theory]
    [InlineData("trades_valid_20.csv")]
    [InlineData("trades_valid_1k.csv")]
    public void ValidSampleFilesPassEveryRule(string fileName)
    {
        var trades = SampleData.ReadTrades(fileName);
        Assert.All(trades, t => Assert.Empty(TradeRules.Validate(t, Today)));
        Assert.Empty(TradeRules.DuplicateTradeIds(trades));
    }

    [Fact]
    public void InvalidSampleFileGetsExactlyTheExpectedReason()
    {
        // trades_invalid.csv says in its `reason` column which rule each row must break.
        var rows = SampleData.ReadCsv("trades_invalid.csv");
        var trades = rows.Select(RawTrade.FromFields).ToList();
        var duplicates = TradeRules.DuplicateTradeIds(trades).ToHashSet();

        for (var i = 0; i < rows.Count; i++)
        {
            var found = Keys(TradeRules.Validate(trades[i], Today)).ToList();
            if (duplicates.Contains(i))
            {
                found.Add("duplicate_trade_id");
            }

            var expected = string.IsNullOrEmpty(rows[i]["reason"])
                ? Array.Empty<string>()
                : new[] { rows[i]["reason"]! };
            Assert.Equal(expected, found);
        }
    }
}

using System.Net;
using Npgsql;

namespace TradeFlow.Tests.Postgres;

/// <summary>
/// The database itself: /health with a real database, the migration history, and the rules built
/// into the tables, which stop bad data even if the application code had a bug.
/// </summary>
[Collection(PostgresTestGroup.Name)]
public sealed class DatabaseTests(PostgresApiFactory factory) : PostgresApiTest(factory)
{
    private const string InsertTrade =
        "INSERT INTO trades (trade_id, trade_date, settlement_date, instrument, side, quantity, price, " +
        "currency, counterparty, trader, status) VALUES (@trade_id, @trade_date, @settlement_date, " +
        "'JKH.N0000', @side, @quantity, @price, @currency, 'ABC Securities', 'Nimal', @status)";

    [PostgresFact]
    public async Task HealthReturns200WithARealDatabase()
    {
        var health = await GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, health.Status);
        Assert.Equal("ok", health.Field("status"));
        Assert.Equal("ok", health.Field("db"));
    }

    [PostgresFact]
    public void TheInitialMigrationWasApplied()
    {
        using var connection = PostgresApiFactory.Open();
        using var command = new NpgsqlCommand(
            "SELECT count(*) FROM \"__EFMigrationsHistory\" WHERE \"MigrationId\" LIKE '%_InitialSchema'",
            connection);
        Assert.Equal(1L, (long)command.ExecuteScalar()!);
    }

    [PostgresTheory]
    [InlineData("HOLD", "1", "1", "LKR", "NEW", null, "ck_trades_side_valid")]
    [InlineData("BUY", "0", "1", "LKR", "NEW", null, "ck_trades_quantity_positive")]
    [InlineData("BUY", "1", "-1", "LKR", "NEW", null, "ck_trades_price_positive")]
    [InlineData("BUY", "1", "1", "lkr", "NEW", null, "ck_trades_currency_iso")]
    [InlineData("BUY", "1", "1", "LKR", "DELETED", null, "ck_trades_status_valid")]
    [InlineData("BUY", "1", "1", "LKR", "NEW", "2026-11-01", "ck_trades_settlement_after_trade")]
    public void TableRulesRejectBadRowsEvenWithoutTheApi(
        string side, string quantity, string price, string currency, string status, string? settlement, string rule)
    {
        var error = Assert.Throws<PostgresException>(() => Insert("X1", side, quantity, price, currency, status, settlement));
        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        Assert.Equal(rule, error.ConstraintName);
    }

    [PostgresFact]
    public void TradeIdIsUniqueInTheTable()
    {
        Insert("X1", "BUY", "1", "1", "LKR", "NEW", null);

        var error = Assert.Throws<PostgresException>(() => Insert("X1", "BUY", "1", "1", "LKR", "NEW", null));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        Assert.Equal("uq_trades_trade_id", error.ConstraintName);
    }

    private static void Insert(
        string tradeId, string side, string quantity, string price, string currency, string status, string? settlement)
    {
        using var connection = PostgresApiFactory.Open();
        using var command = new NpgsqlCommand(InsertTrade, connection);
        command.Parameters.AddWithValue("trade_id", tradeId);
        command.Parameters.AddWithValue("trade_date", new DateOnly(2026, 11, 20));
        command.Parameters.AddWithValue(
            "settlement_date",
            settlement is null ? DBNull.Value : DateOnly.Parse(settlement, System.Globalization.CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("side", side);
        command.Parameters.AddWithValue("quantity", decimal.Parse(quantity, System.Globalization.CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("price", decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("currency", currency);
        command.Parameters.AddWithValue("status", status);
        command.ExecuteNonQuery();
    }
}

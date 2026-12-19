using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using TradeFlow.Core.Validation;
using TradeFlow.Data;
using TradeFlow.Data.Entities;

namespace TradeFlow.Tests;

/// <summary>
/// The EF Core model matches the original Python schema: same tables, columns, constraint
/// and index names. Builds the model only; no database is needed.
/// </summary>
public sealed class DataModelTests
{
    // The design-time model keeps details (such as CHECK constraints) that the runtime model drops.
    private static readonly IModel Model = BuildDesignTimeModel();

    private static IModel BuildDesignTimeModel()
    {
        using var db = new TradeFlowDbContextFactory().CreateDbContext([]);
        return db.GetService<IDesignTimeModel>().Model;
    }

    private static IEntityType Entity<T>() => Model.FindEntityType(typeof(T))!;

    private static string[] Sorted(IEnumerable<string?> names) =>
        names.Select(n => n ?? string.Empty).Order(StringComparer.Ordinal).ToArray();

    [Theory]
    [InlineData(typeof(Trade), "trades")]
    [InlineData(typeof(ImportRun), "import_runs")]
    [InlineData(typeof(RejectedRow), "rejected_rows")]
    [InlineData(typeof(AuditLog), "audit_log")]
    public void TableNames(Type entity, string table) =>
        Assert.Equal(table, Model.FindEntityType(entity)!.GetTableName());

    [Fact]
    public void TradeColumnsAreSnakeCase() =>
        Assert.Equal(
            Sorted(
            [
                "id", "trade_id", "trade_date", "settlement_date", "instrument", "side", "quantity",
                "price", "currency", "counterparty", "trader", "status", "import_run_id",
                "created_at", "updated_at",
            ]),
            Sorted(Entity<Trade>().GetProperties().Select(p => p.GetColumnName())));

    [Fact]
    public void TradeCheckConstraintsMatchThePythonSchema() =>
        Assert.Equal(
            Sorted(
            [
                "ck_trades_currency_iso", "ck_trades_price_positive", "ck_trades_quantity_positive",
                "ck_trades_settlement_after_trade", "ck_trades_side_valid", "ck_trades_status_valid",
            ]),
            Sorted(Entity<Trade>().GetCheckConstraints().Select(c => c.Name)));

    [Fact]
    public void TradeIndexesMatchThePythonSchema()
    {
        var trade = Entity<Trade>();
        Assert.Equal(
            Sorted(
            [
                "ix_trades_import_run_id", "ix_trades_instrument", "ix_trades_side", "ix_trades_status",
                "ix_trades_trade_date", "uq_trades_trade_id",
            ]),
            Sorted(trade.GetIndexes().Select(i => i.GetDatabaseName())));
        Assert.True(trade.GetIndexes().Single(i => i.GetDatabaseName() == "uq_trades_trade_id").IsUnique);
    }

    [Fact]
    public void MoneyColumnsAreExactDecimals()
    {
        var trade = Entity<Trade>();
        Assert.Equal(20, trade.FindProperty(nameof(Trade.Quantity))!.GetPrecision());
        Assert.Equal(4, trade.FindProperty(nameof(Trade.Quantity))!.GetScale());
        Assert.Equal(20, trade.FindProperty(nameof(Trade.Price))!.GetPrecision());
        Assert.Equal(6, trade.FindProperty(nameof(Trade.Price))!.GetScale());
    }

    [Fact]
    public void OtherCheckConstraints()
    {
        Assert.Equal(
            Sorted(
            [
                "ck_import_runs_counts_non_negative", "ck_import_runs_file_format_valid",
                "ck_import_runs_status_valid",
            ]),
            Sorted(Entity<ImportRun>().GetCheckConstraints().Select(c => c.Name)));
        Assert.Equal(
            new[] { "ck_audit_log_action_valid" },
            Sorted(Entity<AuditLog>().GetCheckConstraints().Select(c => c.Name)));
    }

    [Theory]
    [InlineData(typeof(Trade), "fk_trades_import_run_id_import_runs", DeleteBehavior.SetNull)]
    [InlineData(typeof(RejectedRow), "fk_rejected_rows_import_run_id_import_runs", DeleteBehavior.Cascade)]
    [InlineData(typeof(AuditLog), "fk_audit_log_trade_id_trades", DeleteBehavior.Restrict)]
    public void ForeignKeys(Type entity, string name, DeleteBehavior onDelete)
    {
        var key = Model.FindEntityType(entity)!.GetForeignKeys().Single();
        Assert.Equal(name, key.GetConstraintName());
        Assert.Equal(onDelete, key.DeleteBehavior);
    }

    [Fact]
    public void ReasonCodeColumnFitsEveryRejectReason()
    {
        var maxLength = Entity<RejectedRow>().FindProperty(nameof(RejectedRow.ReasonCode))!.GetMaxLength();
        Assert.All(RejectReasons.All, r => Assert.True(r.Key().Length <= maxLength));
    }

    [Fact]
    public void NewTradesStartAsNew() => Assert.Equal(TradeStatus.New, new Trade().Status);

    [Fact]
    public void TheInitialMigrationExists()
    {
        using var db = new TradeFlowDbContextFactory().CreateDbContext([]);
        Assert.Contains(
            db.Database.GetMigrations(),
            name => name.EndsWith("_InitialSchema", StringComparison.Ordinal));
    }
}

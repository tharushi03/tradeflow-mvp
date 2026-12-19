using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;
using TradeFlow.Data;

namespace TradeFlow.Tests.Postgres;

/// <summary>
/// Starts the API in memory against the test database. Once per test run the database is dropped
/// and rebuilt from the EF Core migrations, which also proves the migrations apply to an empty database.
/// </summary>
public sealed class PostgresApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string EmptyAllTables =
        "TRUNCATE audit_log, rejected_rows, trades, import_runs RESTART IDENTITY CASCADE";

    private const string CountTradesSql = "SELECT count(*) FROM trades";

    public async Task InitializeAsync()
    {
        if (!TestDatabase.ShouldRun)
        {
            return;
        }

        await using var db = CreateDbContext();
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
    }

    Task IAsyncLifetime.DisposeAsync() => Task.CompletedTask;

    public static TradeFlowDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<TradeFlowDbContext>().UseNpgsql(TestDatabase.ConnectionString).Options);

    /// <summary>Empty every table, so each test starts from nothing.</summary>
    public static void ResetData() => Execute(EmptyAllTables);

    public static long CountTrades()
    {
        using var connection = Open();
        using var command = new NpgsqlCommand(CountTradesSql, connection);
        return (long)command.ExecuteScalar()!;
    }

    public static NpgsqlConnection Open()
    {
        var connection = new NpgsqlConnection(TestDatabase.ConnectionString);
        connection.Open();
        return connection;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:TradeFlow"] = TestDatabase.ConnectionString }));
    }

    private static void Execute(string sql)
    {
        using var connection = Open();
        using var command = new NpgsqlCommand(sql, connection);
        command.ExecuteNonQuery();
    }
}

/// <summary>All PostgreSQL tests share one API and database and run one at a time.</summary>
[CollectionDefinition(Name)]
public sealed class PostgresTestGroup : ICollectionFixture<PostgresApiFactory>
{
    public const string Name = "Postgres";
}

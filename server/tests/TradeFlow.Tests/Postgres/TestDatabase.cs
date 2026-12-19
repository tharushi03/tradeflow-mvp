using Npgsql;

namespace TradeFlow.Tests.Postgres;

/// <summary>
/// The PostgreSQL database the API tests use: tradeflow_test on localhost by default, or the
/// TEST_DATABASE_CONNECTION environment variable. It is wiped and rebuilt for each test run,
/// so never point it at a database you care about.
/// </summary>
internal static class TestDatabase
{
    private static readonly Lazy<string?> Problem = new(FindProblem);

    public static string ConnectionString { get; } =
        Environment.GetEnvironmentVariable("TEST_DATABASE_CONNECTION")
        ?? "Host=localhost;Port=5432;Database=tradeflow_test;Username=tradeflow;Password=tradeflow";

    /// <summary>REQUIRE_TEST_DB=1 (set in CI): fail instead of skipping when Postgres is down.</summary>
    public static bool Required => Environment.GetEnvironmentVariable("REQUIRE_TEST_DB") == "1";

    /// <summary>True when the API tests should run.</summary>
    public static bool ShouldRun => Required || Problem.Value is null;

    public static string SkipReason =>
        $"PostgreSQL is not reachable ({Problem.Value}). Start it with: docker compose up -d db";

    private static string? FindProblem()
    {
        // Connect to the built-in "postgres" database: the test database may not exist yet.
        var builder = new NpgsqlConnectionStringBuilder(ConnectionString) { Database = "postgres", Timeout = 3 };
        try
        {
            using var connection = new NpgsqlConnection(builder.ConnectionString);
            connection.Open();
            return null;
        }
        catch (NpgsqlException ex)
        {
            return ex.Message;
        }
    }
}

/// <summary>A test that needs PostgreSQL. Skipped, with the reason, when it is not running.</summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (!TestDatabase.ShouldRun)
        {
            Skip = TestDatabase.SkipReason;
        }
    }
}

/// <summary>A theory that needs PostgreSQL. Skipped, with the reason, when it is not running.</summary>
public sealed class PostgresTheoryAttribute : TheoryAttribute
{
    public PostgresTheoryAttribute()
    {
        if (!TestDatabase.ShouldRun)
        {
            Skip = TestDatabase.SkipReason;
        }
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TradeFlow.Data;

/// <summary>
/// Lets the EF tools (dotnet ef migrations ...) build the context without starting the API.
/// Creating a migration never connects to the database; applying one uses ConnectionStrings__TradeFlow
/// if it is set.
/// </summary>
public sealed class TradeFlowDbContextFactory : IDesignTimeDbContextFactory<TradeFlowDbContext>
{
    public TradeFlowDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__TradeFlow")
            ?? TradeFlowDatabase.DefaultConnectionString;
        var options = new DbContextOptionsBuilder<TradeFlowDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        return new TradeFlowDbContext(options);
    }
}

/// <summary>Database settings shared by the API, the tools and the tests.</summary>
public static class TradeFlowDatabase
{
    /// <summary>The local database from docker-compose.yml (user/password tradeflow).</summary>
    public const string DefaultConnectionString =
        "Host=localhost;Port=5432;Database=tradeflow;Username=tradeflow;Password=tradeflow";
}

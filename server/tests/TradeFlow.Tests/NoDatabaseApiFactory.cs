using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace TradeFlow.Tests;

/// <summary>
/// Starts the API in memory, pointed at a database that does not exist (port 1).
/// For tests that must not need PostgreSQL: /health failing, and requests rejected before saving.
/// </summary>
public sealed class NoDatabaseApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:TradeFlow"] =
                    "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=2",
            }));
    }
}

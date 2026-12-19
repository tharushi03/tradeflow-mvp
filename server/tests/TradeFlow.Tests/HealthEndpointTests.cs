using System.Net;
using System.Net.Http.Json;

namespace TradeFlow.Tests;

/// <summary>/health reports whether the API can reach PostgreSQL.</summary>
public sealed class HealthEndpointTests(NoDatabaseApiFactory factory) : IClassFixture<NoDatabaseApiFactory>
{
    [Fact]
    public async Task HealthReturns503WhenTheDatabaseIsUnreachable()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/health", UriKind.Relative));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<HealthBody>();
        Assert.Equal("error", body?.Status);
        Assert.Equal("unreachable", body?.Db);
    }

    private sealed record HealthBody(string Status, string Db);
}

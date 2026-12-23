using TradeFlow.Api.Quality;
using TradeFlow.Data;

namespace TradeFlow.Api.Endpoints;

/// <summary>
/// GET /data-quality (TMS-27): runs the data quality suite on the whole trades table now and
/// returns every check. Always 200: a failed check is a finding, not an error.
/// </summary>
internal static class DataQualityEndpoints
{
    public static void MapDataQualityEndpoints(this IEndpointRouteBuilder app) =>
        app.MapGet("/data-quality", RunAsync)
            .WithTags("data quality")
            .WithSummary("Run the data quality suite on the trades table");

    private static async Task<IResult> RunAsync(TradeFlowDbContext db, CancellationToken cancellationToken) =>
        Results.Ok(await DataQualitySuite.RunAsync(db, cancellationToken));
}

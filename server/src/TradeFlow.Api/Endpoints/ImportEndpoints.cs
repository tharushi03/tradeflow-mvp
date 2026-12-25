using Microsoft.EntityFrameworkCore;
using TradeFlow.Data;

namespace TradeFlow.Api.Endpoints;

/// <summary>
/// Import endpoints.
/// GET /imports/{id}/quality (TMS-30): the data quality report of one import.
/// The upload and the import history (POST /imports, GET /imports) come with TMS-22.
/// </summary>
internal static class ImportEndpoints
{
    public static void MapImportEndpoints(this IEndpointRouteBuilder app)
    {
        var imports = app.MapGroup("/imports").WithTags("imports");
        imports.MapGet("/{importRunId:long}/quality", GetQualityAsync).WithSummary("Data quality report of one import");
    }

    private static async Task<IResult> GetQualityAsync(
        long importRunId, TradeFlowDbContext db, CancellationToken cancellationToken)
    {
        var run = await db.ImportRuns.AsNoTracking().SingleOrDefaultAsync(r => r.Id == importRunId, cancellationToken);
        if (run is null)
        {
            return NotFound($"Import {importRunId} not found.");
        }

        if (run.QualityReport is null)
        {
            return NotFound($"Import {importRunId} has no data quality report, because it did not complete.");
        }

        return Results.Text(run.QualityReport, "application/json");
    }

    private static IResult NotFound(string message) =>
        Results.Json(new { Detail = message }, statusCode: StatusCodes.Status404NotFound);
}

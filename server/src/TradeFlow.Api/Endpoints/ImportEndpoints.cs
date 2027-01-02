using Microsoft.EntityFrameworkCore;
using TradeFlow.Api.Imports;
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

        imports.MapPost("", UploadAsync)
            .WithSummary("Upload a CSV or JSON file and import trades");

        imports.MapGet("", ListAsync)
            .WithSummary("List previous import runs");

        imports.MapGet("/{importRunId:long}/quality", GetQualityAsync)
            .WithSummary("Data quality report of one import");
    }

    // POST /imports
    private static async Task<IResult> UploadAsync(
        HttpRequest request,
        ImportService importService,
        CancellationToken cancellationToken)
    {
        if (!request.HasFormContentType)
        {
            return Results.BadRequest(new
            {
                Detail = "Upload a CSV or JSON file using multipart/form-data."
            });
        }

        IFormCollection form;

        try
        {
            form = await request.ReadFormAsync(cancellationToken);
        }
        catch (InvalidDataException)
        {
            return Results.BadRequest(new
            {
                Detail = "The uploaded form data is invalid."
            });
        }

        var file = form.Files.GetFile("file")
            ?? (form.Files.Count > 0 ? form.Files[0] : null);

        if (file is null)
        {
            return Results.BadRequest(new
            {
                Detail = "Please provide a file using the 'file' field."
            });
        }

        byte[] content;

        await using (var stream = new MemoryStream())
        {
            await file.CopyToAsync(stream, cancellationToken);
            content = stream.ToArray();
        }

        var importedBy = CurrentUser.Name(request);

        var result = await importService.ImportAsync(
            content,
            file.FileName,
            importedBy,
            cancellationToken: cancellationToken);

        if (result.Outcome == ImportOutcome.FileRejected)
        {
            return Results.Json(
                new { Detail = result.Error },
                statusCode: StatusCodes.Status422UnprocessableEntity);
        }

        if (result.Outcome == ImportOutcome.Failed)
        {
            return Results.Json(
                new
                {
                    Detail = result.Error,
                    ImportRunId = result.ImportRunId
                },
                statusCode: StatusCodes.Status500InternalServerError);
        }

        return Results.Ok(new
        {
            ImportRunId = result.ImportRunId,
            Status = "COMPLETED",
            Total = result.Total,
            Accepted = result.Accepted,
            Rejected = result.Rejected,
            Reasons = result.Reasons
        });
    }

    // GET /imports
    private static async Task<IResult> ListAsync(
        TradeFlowDbContext db,
        CancellationToken cancellationToken)
    {
        var items = await db.ImportRuns
            .AsNoTracking()
            .OrderByDescending(r => r.StartedAt)
            .ThenByDescending(r => r.Id)
            .Select(r => new
            {
                r.Id,
                r.FileName,
                r.FileFormat,
                r.ImportedBy,
                r.Status,
                r.TotalRows,
                r.AcceptedCount,
                r.RejectedCount,
                r.StartedAt,
                r.FinishedAt
            })
            .ToListAsync(cancellationToken);

        return Results.Ok(new
        {
            Items = items,
            Total = items.Count
        });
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

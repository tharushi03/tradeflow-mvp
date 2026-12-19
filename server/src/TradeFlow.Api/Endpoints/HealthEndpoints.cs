using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using TradeFlow.Data;

namespace TradeFlow.Api.Endpoints;

internal static class HealthEndpoints
{
    public static void MapHealthEndpoints(this IEndpointRouteBuilder app) =>
        app.MapGet("/health", CheckAsync)
            .WithSummary("200 when the API is up and can reach PostgreSQL, 503 otherwise");

    private static async Task<IResult> CheckAsync(TradeFlowDbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync("SELECT 1", cancellationToken);
        }
        catch (Exception ex) when (ex is DbException or InvalidOperationException or TimeoutException)
        {
            var detail = ex.Message.Length > 200 ? ex.Message[..200] : ex.Message;
            return Results.Json(
                new { Status = "error", Db = "unreachable", Detail = detail },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        return Results.Ok(new { Status = "ok", Db = "ok" });
    }
}

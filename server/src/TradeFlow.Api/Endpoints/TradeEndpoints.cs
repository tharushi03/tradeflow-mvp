using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TradeFlow.Core.Validation;
using TradeFlow.Data;
using TradeFlow.Data.Entities;

namespace TradeFlow.Api.Endpoints;

/// <summary>
/// Trade endpoints.
/// POST /trades (TMS-12): create a trade.
/// GET /trades/{tradeId}, PUT /trades/{tradeId}, POST /trades/{tradeId}/cancel (TMS-16):
/// fetch, amend and cancel one trade. Trades are never deleted: cancel only sets the status.
///
/// Request bodies are checked with the shared rules (TradeFlow.Core, ADR-002). Any broken rule
/// returns 422 with one error per field whose "type" is the reject reason key (ADR-003).
/// </summary>
internal static class TradeEndpoints
{
    private const string UniqueViolation = "23505";

    public static void MapTradeEndpoints(this IEndpointRouteBuilder app)
    {
        var trades = app.MapGroup("/trades").WithTags("trades");
        trades.MapPost("", CreateAsync).WithSummary("Create a trade");
        trades.MapGet("/{tradeId}", GetAsync).WithSummary("Get one trade");
        trades.MapPut("/{tradeId}", AmendAsync).WithSummary("Amend a trade");
        trades.MapPost("/{tradeId}/cancel", CancelAsync).WithSummary("Cancel a trade");
    }

    private static async Task<IResult> CreateAsync(
        HttpRequest request, TradeFlowDbContext db, CancellationToken cancellationToken)
    {
        var (trade, bodyErrors) = await ReadTradeAsync(request, cancellationToken);
        if (trade is null)
        {
            return ApiErrors.Unprocessable(bodyErrors);
        }

        var reasons = TradeRules.Validate(trade);
        if (reasons.Count > 0)
        {
            return ApiErrors.Unprocessable(reasons.Select(r => ApiErrors.Body(
                r.Key(), r.Field(), r.Message(), FieldValue(trade, r.Field()))));
        }

        var tradeId = trade.TradeId!.Trim();
        if (await db.Trades.AnyAsync(t => t.TradeId == tradeId, cancellationToken))
        {
            return DuplicateTradeId(tradeId);
        }

        var entity = new Trade { Status = TradeStatus.New }; // always NEW, whatever the client sent
        ApplyDetails(entity, trade);
        db.Trades.Add(entity);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: UniqueViolation })
        {
            return DuplicateTradeId(tradeId); // two requests with the same trade_id at the same moment
        }

        return Results.Created($"/trades/{Uri.EscapeDataString(entity.TradeId)}", TradeResponse.From(entity));
    }

    private static async Task<IResult> GetAsync(
        string tradeId, TradeFlowDbContext db, CancellationToken cancellationToken)
    {
        var trade = await FindAsync(db, tradeId, cancellationToken);
        return trade is null ? NotFound(tradeId) : Results.Ok(TradeResponse.From(trade));
    }

    /// <summary>
    /// Replace a trade's details; the status becomes AMENDED. The body is the full trade, checked
    /// with the same rules as create. Its trade_id must match the URL: a trade ID cannot change.
    /// </summary>
    private static async Task<IResult> AmendAsync(
        string tradeId, HttpRequest request, TradeFlowDbContext db, CancellationToken cancellationToken)
    {
        var (trade, bodyErrors) = await ReadTradeAsync(request, cancellationToken);
        if (trade is null)
        {
            return ApiErrors.Unprocessable(bodyErrors);
        }

        var reasons = TradeRules.Validate(trade);
        if (reasons.Count > 0)
        {
            return ApiErrors.Unprocessable(reasons.Select(r => ApiErrors.Body(
                r.Key(), r.Field(), r.Message(), FieldValue(trade, r.Field()))));
        }

        var entity = await FindAsync(db, tradeId, cancellationToken);
        if (entity is null)
        {
            return NotFound(tradeId);
        }

        if (trade.TradeId!.Trim() != entity.TradeId)
        {
            return ApiErrors.Unprocessable(
            [
                ApiErrors.Body("trade_id_immutable", "trade_id", "Trade ID cannot be changed.", trade.TradeId),
            ]);
        }

        if (entity.Status == TradeStatus.Cancelled)
        {
            return Results.Json(
                new { Detail = $"Trade {tradeId} is cancelled and cannot be amended." },
                statusCode: StatusCodes.Status409Conflict);
        }

        ApplyDetails(entity, trade);
        entity.Status = TradeStatus.Amended;
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(TradeResponse.From(entity));
    }

    /// <summary>
    /// Set the status to CANCELLED. The trade is kept, never deleted. Cancelling a trade that is
    /// already cancelled changes nothing and returns it as it is.
    /// </summary>
    private static async Task<IResult> CancelAsync(
        string tradeId, TradeFlowDbContext db, CancellationToken cancellationToken)
    {
        var trade = await FindAsync(db, tradeId, cancellationToken);
        if (trade is null)
        {
            return NotFound(tradeId);
        }

        if (trade.Status != TradeStatus.Cancelled)
        {
            trade.Status = TradeStatus.Cancelled;
            await db.SaveChangesAsync(cancellationToken);
        }

        return Results.Ok(TradeResponse.From(trade));
    }

    private static Task<Trade?> FindAsync(TradeFlowDbContext db, string tradeId, CancellationToken cancellationToken) =>
        db.Trades.SingleOrDefaultAsync(t => t.TradeId == tradeId, cancellationToken);

    private static IResult NotFound(string tradeId) =>
        Results.Json(new { Detail = $"Trade {tradeId} not found." }, statusCode: StatusCodes.Status404NotFound);

    /// <summary>
    /// Copy a trade's validated details onto the entity (everything except status).
    /// Also used by the import (ImportService), so imported trades are stored exactly the same way.
    /// </summary>
    internal static void ApplyDetails(Trade entity, RawTrade trade)
    {
        entity.TradeId = trade.TradeId!.Trim();
        entity.TradeDate = TradeRules.ParseDate(trade.TradeDate)!.Value;
        entity.SettlementDate = TradeRules.ParseDate(trade.SettlementDate);
        entity.Instrument = trade.Instrument!.Trim();
        entity.Side = trade.Side!.Trim();
        entity.Quantity = TradeRules.ParsePositiveDecimal(trade.Quantity)!.Value;
        entity.Price = TradeRules.ParsePositiveDecimal(trade.Price)!.Value;
        entity.Currency = trade.Currency!.Trim();
        entity.Counterparty = trade.Counterparty!.Trim();
        entity.Trader = trade.Trader!.Trim();
    }

    private static IResult DuplicateTradeId(string tradeId) =>
        ApiErrors.Unprocessable(
        [
            ApiErrors.Body(
                RejectReason.DuplicateTradeId.Key(),
                "trade_id",
                RejectReason.DuplicateTradeId.Message(),
                tradeId),
        ]);

    /// <summary>
    /// Reads the JSON body into a <see cref="RawTrade"/>. Numbers keep their exact text,
    /// null and missing become null, unknown fields (such as status) are ignored.
    /// Returns errors instead when the body is not a JSON object or a field is not a single value.
    /// </summary>
    private static async Task<(RawTrade? Trade, List<ApiError> Errors)> ReadTradeAsync(
        HttpRequest request, CancellationToken cancellationToken)
    {
        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
        }
        catch (JsonException)
        {
            return (null, [new ApiError("json_invalid", ["body"], "The request body must be valid JSON.", null)]);
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return (null, [new ApiError("model_type", ["body"], "The request body must be a JSON object.", null)]);
            }

            var fields = new Dictionary<string, string?>(StringComparer.Ordinal);
            var errors = new List<ApiError>();
            foreach (var property in document.RootElement.EnumerateObject())
            {
                var value = property.Value;
                switch (value.ValueKind)
                {
                    case JsonValueKind.String:
                        fields[property.Name] = value.GetString();
                        break;
                    case JsonValueKind.Null:
                        fields[property.Name] = null;
                        break;
                    case JsonValueKind.Object or JsonValueKind.Array:
                        if (RawTrade.RequiredFields.Contains(property.Name))
                        {
                            errors.Add(ApiErrors.Body(
                                "single_value", property.Name, "Must be a single value.", value.GetRawText()));
                        }

                        break;
                    default:
                        fields[property.Name] = value.GetRawText(); // numbers keep their digits: 195.50
                        break;
                }
            }

            return errors.Count > 0 ? (null, errors) : (RawTrade.FromFields(fields), errors);
        }
    }

    private static string? FieldValue(RawTrade trade, string field) => field switch
    {
        "trade_id" => trade.TradeId,
        "trade_date" => trade.TradeDate,
        "settlement_date" => trade.SettlementDate,
        "instrument" => trade.Instrument,
        "side" => trade.Side,
        "quantity" => trade.Quantity,
        "price" => trade.Price,
        "currency" => trade.Currency,
        "counterparty" => trade.Counterparty,
        "trader" => trade.Trader,
        _ => null,
    };
}

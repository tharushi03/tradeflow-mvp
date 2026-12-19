using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TradeFlow.Core.Validation;
using TradeFlow.Data;
using TradeFlow.Data.Entities;

namespace TradeFlow.Api.Endpoints;

/// <summary>
/// Trade endpoints. POST /trades (TMS-12): create a trade.
/// The body is checked with the shared rules (TradeFlow.Core, ADR-002). Any broken rule returns
/// 422 with one error per field whose "type" is the reject reason key (ADR-003).
/// </summary>
internal static class TradeEndpoints
{
    private const string UniqueViolation = "23505";

    public static void MapTradeEndpoints(this IEndpointRouteBuilder app)
    {
        var trades = app.MapGroup("/trades").WithTags("trades");
        trades.MapPost("", CreateAsync).WithSummary("Create a trade");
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

        var entity = new Trade
        {
            TradeId = tradeId,
            TradeDate = TradeRules.ParseDate(trade.TradeDate)!.Value,
            SettlementDate = TradeRules.ParseDate(trade.SettlementDate),
            Instrument = trade.Instrument!.Trim(),
            Side = trade.Side!.Trim(),
            Quantity = TradeRules.ParsePositiveDecimal(trade.Quantity)!.Value,
            Price = TradeRules.ParsePositiveDecimal(trade.Price)!.Value,
            Currency = trade.Currency!.Trim(),
            Counterparty = trade.Counterparty!.Trim(),
            Trader = trade.Trader!.Trim(),
            Status = TradeStatus.New, // a new trade always starts as NEW, whatever the client sent
        };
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

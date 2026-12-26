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
        trades.MapGet("", ListAsync).WithSummary("List trades");
        trades.MapGet("/{tradeId}", GetAsync).WithSummary("Get one trade");
        trades.MapPut("/{tradeId}", AmendAsync).WithSummary("Amend a trade");
        trades.MapPost("/{tradeId}/cancel", CancelAsync).WithSummary("Cancel a trade");
    }
    /// <summary>
    /// List trades with search, filtering and pagination (TMS-13).
    /// </summary>
    private static async Task<IResult> ListAsync(
    TradeFlowDbContext db,
    string? q,
    string? instrument,
    string? side,
    string? status,
    string? date_from,
    string? date_to,
    string? page,
    string? page_size,
    CancellationToken cancellationToken)
    {
        var errors = new List<ApiError>();

        // Validate date filters.
        var dateFrom = TradeRules.ParseDate(date_from);
        var dateTo = TradeRules.ParseDate(date_to);

        if (date_from is not null && dateFrom is null)
        {
            errors.Add(ApiErrors.Query(
                "invalid_date", "date_from",
                "Date must be YYYY-MM-DD.", date_from));
        }

        if (date_to is not null && dateTo is null)
        {
            errors.Add(ApiErrors.Query(
                "invalid_date", "date_to",
                "Date must be YYYY-MM-DD.", date_to));
        }

        // Validate side.
        if (side is not null && side is not ("BUY" or "SELL"))
        {
            errors.Add(ApiErrors.Query(
                "invalid_side", "side",
                "Side must be BUY or SELL.", side));
        }

        // Validate status.
        if (status is not null && status is not
            (TradeStatus.New or TradeStatus.Amended or TradeStatus.Cancelled))
        {
            errors.Add(ApiErrors.Query(
                "invalid_status", "status",
                "Status must be NEW, AMENDED or CANCELLED.", status));
        }

        // Validate pagination.
        if (!int.TryParse(page ?? "1", out var pageNumber) || pageNumber < 1)
        {
            errors.Add(ApiErrors.Query(
                "invalid_page", "page",
                "Page must be an integer greater than or equal to 1.", page));
        }

        if (!int.TryParse(page_size ?? "25", out var pageSize)
            || pageSize < 1 || pageSize > 100)
        {
            errors.Add(ApiErrors.Query(
                "invalid_page_size", "page_size",
                "Page size must be between 1 and 100.", page_size));
        }

        if (errors.Count > 0)
        {
            return ApiErrors.Unprocessable(errors);
        }

        // Start a read-only database query.
        IQueryable<Trade> query = db.Trades.AsNoTracking();

        // Case-insensitive text search.
        if (!string.IsNullOrWhiteSpace(q))
        {
            var search = q.Trim()
                .Replace("\\", "\\\\")
                .Replace("%", "\\%")
                .Replace("_", "\\_");

            var pattern = $"%{search}%";

            query = query.Where(t =>
                EF.Functions.ILike(t.TradeId, pattern, "\\") ||
                EF.Functions.ILike(t.Instrument, pattern, "\\") ||
                EF.Functions.ILike(t.Counterparty, pattern, "\\") ||
                EF.Functions.ILike(t.Trader, pattern, "\\"));
        }

        // Apply filters.
        if (!string.IsNullOrWhiteSpace(instrument))
        {
            query = query.Where(t => t.Instrument == instrument);
        }

        if (side is not null)
        {
            query = query.Where(t => t.Side == side);
        }

        if (status is not null)
        {
            query = query.Where(t => t.Status == status);
        }

        if (dateFrom is { } from)
        {
            query = query.Where(t => t.TradeDate >= from);
        }

        if (dateTo is { } to)
        {
            query = query.Where(t => t.TradeDate <= to);
        }

        // Count matching trades before pagination.
        var total = await query.CountAsync(cancellationToken);

        var pages = (int)Math.Ceiling((double)total / pageSize);

        // Sort newest first and retrieve the requested page.
        var items = new List<Trade>();

        if (pageNumber <= pages)
        {
            items = await query
                .OrderByDescending(t => t.TradeDate)
                .ThenByDescending(t => t.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);
        }

        // Return the response expected by the frontend.
        return Results.Ok(new
        {
            Items = items.Select(TradeResponse.From).ToList(),
            Total = total,
            Page = pageNumber,
            PageSize = pageSize,
            Pages = pages
        });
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


        var entity = new Trade { Status = TradeStatus.New };
        ApplyDetails(entity, trade);

        var changedBy = CurrentUser.Name(request);

        await using var transaction =
            await db.Database.BeginTransactionAsync(cancellationToken);

        db.Trades.Add(entity);

        try
        {
            // Save the trade and obtain its generated database ID.
            await db.SaveChangesAsync(cancellationToken);

            // Prepare the CREATE audit record.
            AuditTrail.Add(
                db,
                entity,
                AuditTrail.Create,
                changedBy,
                oldValues: null);

            // Save the audit record.
            await db.SaveChangesAsync(cancellationToken);

            // Commit both records together.
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is PostgresException { SqlState: UniqueViolation })
        {
            await transaction.RollbackAsync(cancellationToken);
            return DuplicateTradeId(tradeId);
        }

        return Results.Created(
            $"/trades/{Uri.EscapeDataString(entity.TradeId)}",
            TradeResponse.From(entity));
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
        string tradeId, HttpRequest request, TradeFlowDbContext db,
        CancellationToken cancellationToken)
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

        // Start the transaction before reading the trade.
        await using var transaction =
            await db.Database.BeginTransactionAsync(cancellationToken);

        // Lock the trade to prevent concurrent modifications.
        var entity = await FindForUpdateAsync(
            db, tradeId, cancellationToken);

        if (entity is null)
        {
            return NotFound(tradeId);
        }

        if (trade.TradeId!.Trim() != entity.TradeId)
        {
            return ApiErrors.Unprocessable(
            [
                ApiErrors.Body("trade_id_immutable", "trade_id",
                    "Trade ID cannot be changed.", trade.TradeId),
            ]);
        }

        if (entity.Status == TradeStatus.Cancelled)
        {
            return Results.Json(
                new { Detail = $"Trade {tradeId} is cancelled and cannot be amended." },
                statusCode: StatusCodes.Status409Conflict);
        }

        var oldValues = AuditTrail.Snapshot(entity);
        var changedBy = CurrentUser.Name(request);

        // Update the trade.
        ApplyDetails(entity, trade);
        entity.Status = TradeStatus.Amended;

        await db.SaveChangesAsync(cancellationToken);

        // Record the old and new values.
        AuditTrail.Add(
            db,
            entity,
            AuditTrail.Amend,
            changedBy,
            oldValues);

        await db.SaveChangesAsync(cancellationToken);

        // Commit the trade and audit record together.
        await transaction.CommitAsync(cancellationToken);

        return Results.Ok(TradeResponse.From(entity));
    }


    /// <summary>
    /// Set the status to CANCELLED. The trade is kept, never deleted. Cancelling a trade that is
    /// already cancelled changes nothing and returns it as it is.
    /// </summary>


    private static async Task<IResult> CancelAsync(
        string tradeId,
        HttpRequest request,
        TradeFlowDbContext db,
        CancellationToken cancellationToken)
    {
        // Start the transaction before reading the trade.
        await using var transaction =
            await db.Database.BeginTransactionAsync(cancellationToken);

        // Lock the trade to prevent concurrent modifications.
        var trade = await FindForUpdateAsync(
            db, tradeId, cancellationToken);

        if (trade is null)
        {
            return NotFound(tradeId);
        }

        if (trade.Status != TradeStatus.Cancelled)
        {
            var oldValues = AuditTrail.Snapshot(trade);
            var changedBy = CurrentUser.Name(request);

            // Cancel the trade.
            trade.Status = TradeStatus.Cancelled;

            await db.SaveChangesAsync(cancellationToken);

            // Prepare the CANCEL audit record.
            AuditTrail.Add(
                db,
                trade,
                AuditTrail.Cancel,
                changedBy,
                oldValues);

            await db.SaveChangesAsync(cancellationToken);
        }

        // Commit and release the database lock.
        await transaction.CommitAsync(cancellationToken);

        return Results.Ok(TradeResponse.From(trade));
    }


    private static Task<Trade?> FindAsync(TradeFlowDbContext db, string tradeId, CancellationToken cancellationToken) =>
        db.Trades.SingleOrDefaultAsync(t => t.TradeId == tradeId, cancellationToken);

    private static async Task<Trade?> FindForUpdateAsync(
    TradeFlowDbContext db,
    string tradeId,
    CancellationToken cancellationToken)
    {
        var trades = await db.Trades
            .FromSqlInterpolated(
                $"SELECT * FROM trades WHERE trade_id = {tradeId} FOR UPDATE")
            .ToListAsync(cancellationToken);

        return trades.SingleOrDefault();
    }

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

namespace TradeFlow.Api.Endpoints;

/// <summary>
/// One field-level error, in the same shape the Python (FastAPI) API returned:
/// {"type": "non_positive_price", "loc": ["body", "price"], "msg": "...", "input": "0"}.
/// The website and the tests rely on this shape, so keep it.
/// </summary>
internal sealed record ApiError(string Type, IReadOnlyList<string> Loc, string Msg, string? Input);

internal static class ApiErrors
{
    /// <summary>422 Unprocessable Entity with {"detail": [errors]}.</summary>
    public static IResult Unprocessable(IEnumerable<ApiError> errors) =>
        Results.Json(new { Detail = errors.ToList() }, statusCode: StatusCodes.Status422UnprocessableEntity);

    /// <summary>An error on one field of the request body.</summary>
    public static ApiError Body(string type, string field, string message, string? input) =>
        new(type, ["body", field], message, input);

    /// <summary>An error on one query parameter.</summary>
    public static ApiError Query(string type, string field, string message, string? input) =>
        new(type, ["query", field], message, input);
}

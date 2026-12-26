namespace TradeFlow.Api.Endpoints;

/// <summary>
/// Identifies the acting user from the X-User header.
/// This identity is not verified until authentication
/// is implemented (TMS-44).
/// </summary>
internal static class CurrentUser
{
    public const string Header = "X-User";
    public const string Anonymous = "anonymous";

    private const int MaxLength = 64;

    public static string Name(HttpRequest request)
    {
        var name = request.Headers[Header].ToString().Trim();

        if (name.Length == 0)
        {
            return Anonymous;
        }

        return name.Length <= MaxLength
            ? name
            : name[..MaxLength];
    }
}
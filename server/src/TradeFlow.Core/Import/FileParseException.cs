namespace TradeFlow.Core.Import;

/// <summary>The file as a whole cannot be read. The message is safe to show to the user.</summary>
public sealed class FileParseException : Exception
{
    public FileParseException()
    {
    }

    public FileParseException(string message)
        : base(message)
    {
    }

    public FileParseException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

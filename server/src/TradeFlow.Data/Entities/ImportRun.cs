namespace TradeFlow.Data.Entities;

/// <summary>One uploaded file: who, when, and how many rows were accepted or rejected.</summary>
public class ImportRun
{
    public long Id { get; set; }

    public string FileName { get; set; } = string.Empty;

    /// <summary>CSV or JSON.</summary>
    public string FileFormat { get; set; } = string.Empty;

    public string ImportedBy { get; set; } = string.Empty;

    /// <summary>RUNNING, COMPLETED or FAILED.</summary>
    public string Status { get; set; } = ImportRunStatus.Running;

    public int TotalRows { get; set; }

    public int AcceptedCount { get; set; }

    public int RejectedCount { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset? FinishedAt { get; set; }

    /// <summary>The data quality report (TMS-30) as JSON (jsonb). Null until the import has completed.</summary>
    public string? QualityReport { get; set; }
}

/// <summary>The allowed values of <see cref="ImportRun.Status"/>.</summary>
public static class ImportRunStatus
{
    public const string Running = "RUNNING";
    public const string Completed = "COMPLETED";
    public const string Failed = "FAILED";
}

namespace Oproto.Cedar.Merge;

/// <summary>How serious a <see cref="MergeDiagnostic"/> is.</summary>
public enum MergeSeverity
{
    /// <summary>The merge fails. No merged output is produced.</summary>
    Error,

    /// <summary>The merge goes on. The result is still valid.</summary>
    Warning,
}

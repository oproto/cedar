using Oproto.Cedar.Merge.Internal;

namespace Oproto.Cedar.Merge;

/// <summary>
/// The outcome of a merge. When it failed, the merged outputs are null: there is never a partial schema or manifest.
/// The texts have no trailing newline. A file that holds one should end with a single <c>\n</c>.
/// </summary>
public sealed class MergeResult
{
    private readonly string? _putSchemaJson;
    private readonly string? _policyStatements;

    internal MergeResult(
        MergeReport report,
        string? schemaJson,
        string? policyManifestJson,
        string? putSchemaJson,
        string? policyStatements)
    {
        Report = report;
        SchemaJson = report.Succeeded ? schemaJson : null;
        PolicyManifestJson = report.Succeeded ? policyManifestJson : null;
        _putSchemaJson = report.Succeeded ? putSchemaJson : null;
        _policyStatements = report.Succeeded ? policyStatements : null;
    }

    /// <summary>True when there is no error diagnostic.</summary>
    public bool Succeeded => Report.Succeeded;

    /// <summary>The merged Cedar JSON schema, with sorted keys, or null when the merge failed.</summary>
    public string? SchemaJson { get; }

    /// <summary>The merged policy manifest, or null when the merge failed.</summary>
    public string? PolicyManifestJson { get; }

    /// <summary>The report.</summary>
    public MergeReport Report { get; }

    /// <summary>The diagnostics of the report.</summary>
    public IReadOnlyList<MergeDiagnostic> Diagnostics => Report.Diagnostics;

    /// <summary>The input of <c>aws verifiedpermissions put-schema</c>: <c>{"cedarJson": "&lt;compact schema, escaped&gt;"}</c>.</summary>
    /// <returns>The JSON text, or null when the merge failed.</returns>
    public string? PutSchemaJson() => _putSchemaJson;

    /// <summary>The merged policy statements, sorted by policy name and joined with a blank line, for <c>cedar validate --policies</c>.</summary>
    /// <returns>The text (empty when there are no policies), or null when the merge failed.</returns>
    public string? PolicyStatements() => _policyStatements;

    /// <summary>Returns a new result with more diagnostics, for example the finding of an external check. An added error fails the result and drops its outputs.</summary>
    /// <param name="diagnostics">The diagnostics to add.</param>
    /// <returns>The new result. This instance is unchanged.</returns>
    public MergeResult WithDiagnostics(IEnumerable<MergeDiagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        var all = new List<MergeDiagnostic>(Report.Diagnostics);
        all.AddRange(diagnostics);
        all.Sort(DiagnosticOrder.Instance);
        var errors = all.Count(d => d.Severity == MergeSeverity.Error);
        var warnings = all.Count - errors;
        var counts = Report.Counts with { Errors = errors, Warnings = warnings };
        var report = new MergeReport(Report.Profile, errors == 0, Report.Sources, counts, all);
        return new MergeResult(report, SchemaJson, PolicyManifestJson, _putSchemaJson, _policyStatements);
    }
}

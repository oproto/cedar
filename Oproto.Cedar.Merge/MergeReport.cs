using Oproto.Cedar.Merge.Internal;

namespace Oproto.Cedar.Merge;

/// <summary>A source as the report lists it.</summary>
/// <param name="Name">The name of the source.</param>
/// <param name="Assembly">The assembly name of the source, or null.</param>
/// <param name="SchemaFile">The display path of the schema file, or null.</param>
/// <param name="ExternalsFile">The display path of the externals file, or null.</param>
/// <param name="PoliciesFile">The display path of the policy manifest, or null.</param>
public sealed record MergeReportSource(string Name, string? Assembly, string? SchemaFile, string? ExternalsFile, string? PoliciesFile);

/// <summary>The counts of a merge. The item counts and <see cref="SchemaBytes"/> are 0 when the merge did not get far enough to compute them.</summary>
/// <param name="Sources">The number of sources.</param>
/// <param name="Namespaces">The number of namespaces of the merged schema.</param>
/// <param name="EntityTypes">The number of entity types of the merged schema.</param>
/// <param name="CommonTypes">The number of common types of the merged schema.</param>
/// <param name="Actions">The number of actions of the merged schema.</param>
/// <param name="Policies">The number of merged policies.</param>
/// <param name="Templates">The number of merged policies of kind <c>template</c>.</param>
/// <param name="SchemaBytes">The compact UTF-8 size of the merged schema.</param>
/// <param name="Errors">The number of error diagnostics.</param>
/// <param name="Warnings">The number of warning diagnostics.</param>
public sealed record MergeReportCounts(
    int Sources,
    int Namespaces,
    int EntityTypes,
    int CommonTypes,
    int Actions,
    int Policies,
    int Templates,
    int SchemaBytes,
    int Errors,
    int Warnings);

/// <summary>What a merge found: the profile, the sources, the counts and the diagnostics. It holds no timestamp, no version and no absolute path.</summary>
public sealed class MergeReport
{
    internal MergeReport(
        string profile,
        bool succeeded,
        IReadOnlyList<MergeReportSource> sources,
        MergeReportCounts counts,
        IReadOnlyList<MergeDiagnostic> diagnostics)
    {
        Profile = profile;
        Succeeded = succeeded;
        Sources = sources;
        Counts = counts;
        Diagnostics = diagnostics;
    }

    /// <summary>The name of the target profile.</summary>
    public string Profile { get; }

    /// <summary>True when there is no error diagnostic.</summary>
    public bool Succeeded { get; }

    /// <summary>The sources in ordinal order of their names.</summary>
    public IReadOnlyList<MergeReportSource> Sources { get; }

    /// <summary>The counts.</summary>
    public MergeReportCounts Counts { get; }

    /// <summary>The diagnostics in a fixed order: by code, path, sources and message.</summary>
    public IReadOnlyList<MergeDiagnostic> Diagnostics { get; }

    /// <summary>The report as JSON, without a trailing newline. The same merge always gives the same text.</summary>
    /// <returns>The JSON text.</returns>
    public string ToJson()
    {
        var writer = new JsonTextWriter(compact: false);
        writer.StartObject();
        writer.WriteInteger("formatVersion", 1);
        writer.WriteString("profile", Profile);
        writer.WriteBoolean("succeeded", Succeeded);
        writer.WritePropertyName("sources");
        writer.StartArray();
        foreach (var source in Sources)
        {
            writer.StartObject();
            writer.WriteString("name", source.Name);
            writer.WriteStringOrNull("assembly", source.Assembly);
            writer.WriteStringOrNull("schemaFile", source.SchemaFile);
            writer.WriteStringOrNull("externalsFile", source.ExternalsFile);
            writer.WriteStringOrNull("policiesFile", source.PoliciesFile);
            writer.EndObject();
        }

        writer.EndArray();
        writer.WritePropertyName("counts");
        writer.StartObject();
        writer.WriteInteger("sources", Counts.Sources);
        writer.WriteInteger("namespaces", Counts.Namespaces);
        writer.WriteInteger("entityTypes", Counts.EntityTypes);
        writer.WriteInteger("commonTypes", Counts.CommonTypes);
        writer.WriteInteger("actions", Counts.Actions);
        writer.WriteInteger("policies", Counts.Policies);
        writer.WriteInteger("templates", Counts.Templates);
        writer.WriteInteger("schemaBytes", Counts.SchemaBytes);
        writer.WriteInteger("errors", Counts.Errors);
        writer.WriteInteger("warnings", Counts.Warnings);
        writer.EndObject();
        writer.WritePropertyName("diagnostics");
        writer.StartArray();
        foreach (var diagnostic in Diagnostics)
        {
            writer.StartObject();
            writer.WriteString("code", diagnostic.Code);
            writer.WriteString("severity", diagnostic.Severity == MergeSeverity.Error ? "error" : "warning");
            writer.WriteString("message", diagnostic.Message);
            writer.WriteStringArray("sources", diagnostic.Sources);
            writer.WriteStringOrNull("path", diagnostic.Path);
            writer.EndObject();
        }

        writer.EndArray();
        writer.EndObject();
        return writer.ToString();
    }
}

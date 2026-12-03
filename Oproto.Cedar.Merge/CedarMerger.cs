using System.Text;
using Oproto.Cedar.Merge.Internal;

namespace Oproto.Cedar.Merge;

/// <summary>
/// Merges the schema fragments and policy manifests of several projects into one schema and one policy set.
/// The merge works on text in memory and never touches the file system.
/// </summary>
public static class CedarMerger
{
    /// <summary>
    /// Merges the sources. The stages run in order and a stage with errors stops the later ones, but reports all of
    /// its own errors: load, combine, resolve references, check stubs, merge policies, then the target profile.
    /// The result does not depend on the order of <paramref name="sources"/>.
    /// </summary>
    /// <param name="sources">The sources. Their names must be unique.</param>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <returns>The result. It holds diagnostics instead of throwing for problems in the fragments.</returns>
    /// <exception cref="ArgumentException">A source is null or two sources have the same name.</exception>
    public static MergeResult Merge(IReadOnlyList<FragmentSource> sources, MergeOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var profile = (options ?? new MergeOptions()).Profile;
        var ordered = new List<FragmentSource>(sources.Count);
        foreach (var source in sources)
        {
            if (source == null)
            {
                throw new ArgumentException("A source is null.", nameof(sources));
            }

            ordered.Add(source);
        }

        ordered.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        for (var i = 1; i < ordered.Count; i++)
        {
            if (string.Equals(ordered[i].Name, ordered[i - 1].Name, StringComparison.Ordinal))
            {
                throw new ArgumentException($"Two sources are named '{ordered[i].Name}'.", nameof(sources));
            }
        }

        var reportSources = ordered
            .Select(s => new MergeReportSource(s.Name, s.AssemblyName, s.SchemaFile, s.ExternalsFile, s.PoliciesFile))
            .ToList();
        var diagnostics = new List<MergeDiagnostic>();

        var loaded = SourceLoader.Load(ordered, diagnostics);
        if (HasErrors(diagnostics))
        {
            return Fail(profile, reportSources, diagnostics, null);
        }

        var combined = SchemaMerger.Combine(loaded, diagnostics);
        if (HasErrors(diagnostics))
        {
            return Fail(profile, reportSources, diagnostics, null);
        }

        ReferenceResolver.Resolve(combined, diagnostics);
        if (HasErrors(diagnostics))
        {
            return Fail(profile, reportSources, diagnostics, null);
        }

        StubChecker.Check(loaded, combined, diagnostics);
        if (HasErrors(diagnostics))
        {
            return Fail(profile, reportSources, diagnostics, null);
        }

        var policies = PolicyMerger.Merge(loaded, diagnostics);
        if (HasErrors(diagnostics))
        {
            return Fail(profile, reportSources, diagnostics, null);
        }

        var schemaNode = combined.ToNode();
        var compactSchema = JsonTextWriter.Serialize(schemaNode, compact: true, sortKeys: true);
        var schemaBytes = Encoding.UTF8.GetByteCount(compactSchema);
        var counts = CountItems(ordered.Count, combined, policies, schemaBytes);

        var input = new ProfileInput(
            combined.SortedNamespaces
                .Select(ns => new ProfileNamespace(ns, combined.Namespaces[ns].Owners.ToArray()))
                .ToList(),
            schemaBytes,
            policies
                .Select(p => new ProfilePolicy(p.Name, p.Kind, Encoding.UTF8.GetByteCount(p.Statement), p.Sources.OrderBy(s => s, StringComparer.Ordinal).ToArray()))
                .ToList(),
            SourceNamespaces(loaded));
        diagnostics.AddRange(profile.Check(input));

        return Build(profile, reportSources, diagnostics, counts, schemaNode, compactSchema, policies);
    }

    private static bool HasErrors(List<MergeDiagnostic> diagnostics) => diagnostics.Any(d => d.Severity == MergeSeverity.Error);

    private static MergeResult Fail(
        ITargetProfile profile,
        List<MergeReportSource> sources,
        List<MergeDiagnostic> diagnostics,
        MergeReportCounts? counts)
    {
        diagnostics.Sort(DiagnosticOrder.Instance);
        var errors = diagnostics.Count(d => d.Severity == MergeSeverity.Error);
        var withErrors = (counts ?? new MergeReportCounts(sources.Count, 0, 0, 0, 0, 0, 0, 0, 0, 0))
            with { Errors = errors, Warnings = diagnostics.Count - errors };
        var report = new MergeReport(profile.Name, false, sources, withErrors, diagnostics);
        return new MergeResult(report, null, null, null, null);
    }

    private static MergeResult Build(
        ITargetProfile profile,
        List<MergeReportSource> sources,
        List<MergeDiagnostic> diagnostics,
        MergeReportCounts counts,
        JNode schemaNode,
        string compactSchema,
        List<MergedPolicy> policies)
    {
        if (HasErrors(diagnostics))
        {
            return Fail(profile, sources, diagnostics, counts);
        }

        diagnostics.Sort(DiagnosticOrder.Instance);
        var report = new MergeReport(
            profile.Name,
            true,
            sources,
            counts with { Errors = 0, Warnings = diagnostics.Count },
            diagnostics);

        var putSchema = new JsonTextWriter(compact: false);
        putSchema.StartObject();
        putSchema.WriteString("cedarJson", compactSchema);
        putSchema.EndObject();

        return new MergeResult(
            report,
            JsonTextWriter.Serialize(schemaNode, compact: false, sortKeys: true),
            WriteManifest(policies),
            putSchema.ToString(),
            string.Join("\n\n", policies.Select(p => p.Statement)));
    }

    private static MergeReportCounts CountItems(int sourceCount, CombinedSchema combined, List<MergedPolicy> policies, int schemaBytes)
    {
        var entityTypes = 0;
        var commonTypes = 0;
        var actions = 0;
        foreach (var space in combined.Namespaces.Values)
        {
            entityTypes += space.Count("entityTypes");
            commonTypes += space.Count("commonTypes");
            actions += space.Count("actions");
        }

        return new MergeReportCounts(
            sourceCount,
            combined.Namespaces.Count,
            entityTypes,
            commonTypes,
            actions,
            policies.Count,
            policies.Count(p => p.Kind == "template"),
            schemaBytes,
            0,
            0);
    }

    private static IReadOnlyList<ProfileSourceNamespace> SourceNamespaces(List<LoadedSource> loaded)
    {
        var result = new List<ProfileSourceNamespace>();
        foreach (var source in loaded)
        {
            result.Add(new ProfileSourceNamespace(source.Name, "externals", source.ExternalsNamespace));
            if (source.PoliciesNamespace != null)
            {
                result.Add(new ProfileSourceNamespace(source.Name, "policies", source.PoliciesNamespace));
            }
        }

        return result;
    }

    private static string WriteManifest(List<MergedPolicy> policies)
    {
        var writer = new JsonTextWriter(compact: false);
        writer.StartObject();
        writer.WriteInteger("formatVersion", 1);
        writer.WritePropertyName("policies");
        writer.StartArray();
        foreach (var policy in policies)
        {
            writer.StartObject();
            writer.WriteString("name", policy.Name);
            writer.WriteString("kind", policy.Kind);
            if (policy.Description != null)
            {
                writer.WriteString("description", policy.Description);
            }

            writer.WriteString("statement", policy.Statement);
            writer.WriteStringArray("sources", policy.Sources.OrderBy(s => s, StringComparer.Ordinal));
            writer.EndObject();
        }

        writer.EndArray();
        writer.EndObject();
        return writer.ToString();
    }
}

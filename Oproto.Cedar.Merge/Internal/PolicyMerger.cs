namespace Oproto.Cedar.Merge.Internal;

/// <summary>A policy of the merged manifest.</summary>
internal sealed class MergedPolicy
{
    public MergedPolicy(string name, string kind, string? description, string statement, string firstSource)
    {
        Name = name;
        Kind = kind;
        Description = description;
        Statement = statement;
        Sources.Add(firstSource);
    }

    public string Name { get; }

    public string Kind { get; }

    public string? Description { get; }

    public string Statement { get; }

    public List<string> Sources { get; } = new List<string>();
}

/// <summary>Stage 5: merge the policies by name.</summary>
internal static class PolicyMerger
{
    public static List<MergedPolicy> Merge(IReadOnlyList<LoadedSource> sources, List<MergeDiagnostic> diagnostics)
    {
        var byName = new Dictionary<string, MergedPolicy>(StringComparer.Ordinal);
        foreach (var source in sources)
        {
            if (source.Policies == null)
            {
                continue;
            }

            var list = source.Policies.Get("policies")!;
            for (var i = 0; i < list.Items.Count; i++)
            {
                var entry = list.Items[i];
                var name = entry.Get("name")!.Text!;
                var kind = entry.Get("kind")!.Text!;
                var statement = entry.Get("statement")!.Text!;
                var description = entry.Get("description")?.Text;
                if (kind != "static" && kind != "template")
                {
                    diagnostics.Add(Diag.Error(
                        MergeCodes.InvalidLayout,
                        $"The policies file of source '{source.Name}' has an unexpected layout: the kind of policy '{name}' must be 'static' or 'template', not '{kind}'.",
                        new[] { source.Name },
                        "/policies/" + i + "/kind"));
                    continue;
                }

                if (!byName.TryGetValue(name, out var existing))
                {
                    byName[name] = new MergedPolicy(name, kind, description, statement, source.Name);
                }
                else if (existing.Kind == kind
                    && string.Equals(existing.Statement, statement, StringComparison.Ordinal)
                    && string.Equals(existing.Description, description, StringComparison.Ordinal))
                {
                    if (!existing.Sources.Contains(source.Name))
                    {
                        existing.Sources.Add(source.Name);
                    }
                }
                else
                {
                    diagnostics.Add(Diag.Error(
                        MergeCodes.PolicyConflict,
                        $"The policy '{name}' is defined differently in '{existing.Sources[0]}' and '{source.Name}'.",
                        new[] { existing.Sources[0], source.Name },
                        Diag.Pointer("policies", name)));
                }
            }
        }

        return byName.Values.OrderBy(p => p.Name, StringComparer.Ordinal).ToList();
    }
}

namespace Oproto.Cedar.Merge.Internal;

/// <summary>An item (entity type, common type, action or other section member) of the combined schema and the sources that define it identically.</summary>
internal sealed class CombinedItem
{
    public CombinedItem(JNode node, string firstSource)
    {
        Node = node;
        Owners.Add(firstSource);
    }

    public JNode Node { get; }

    public List<string> Owners { get; } = new List<string>();
}

/// <summary>One namespace of the combined schema: its sections, the items of each, and the sources that have the namespace.</summary>
internal sealed class CombinedNamespace
{
    public List<string> Owners { get; } = new List<string>();

    public Dictionary<string, Dictionary<string, CombinedItem>> Sections { get; } =
        new Dictionary<string, Dictionary<string, CombinedItem>>(StringComparer.Ordinal);

    public CombinedItem? Find(string section, string name)
    {
        if (Sections.TryGetValue(section, out var items) && items.TryGetValue(name, out var item))
        {
            return item;
        }

        return null;
    }

    public int Count(string section) => Sections.TryGetValue(section, out var items) ? items.Count : 0;
}

/// <summary>The schema of all sources, combined.</summary>
internal sealed class CombinedSchema
{
    public Dictionary<string, CombinedNamespace> Namespaces { get; } =
        new Dictionary<string, CombinedNamespace>(StringComparer.Ordinal);

    public IEnumerable<string> SortedNamespaces => Namespaces.Keys.OrderBy(k => k, StringComparer.Ordinal);

    public CombinedItem? Find(string ns, string section, string name) =>
        Namespaces.TryGetValue(ns, out var space) ? space.Find(section, name) : null;

    /// <summary>The combined schema as a tree. Keys are not sorted here: the writer sorts them.</summary>
    public JNode ToNode()
    {
        var root = JNode.Object();
        foreach (var ns in SortedNamespaces)
        {
            var namespaceNode = JNode.Object();
            foreach (var section in Namespaces[ns].Sections)
            {
                var sectionNode = JNode.Object();
                foreach (var item in section.Value)
                {
                    sectionNode.Set(item.Key, item.Value.Node);
                }

                namespaceNode.Set(section.Key, sectionNode);
            }

            root.Set(ns, namespaceNode);
        }

        return root;
    }
}

/// <summary>
/// Stage 2: combine the schemas. Per namespace, section and item name the first definition wins. A later identical
/// definition only adds its source to the owners. A different one is an error.
/// </summary>
internal static class SchemaMerger
{
    public static CombinedSchema Combine(IReadOnlyList<LoadedSource> sources, List<MergeDiagnostic> diagnostics)
    {
        var combined = new CombinedSchema();
        foreach (var source in sources)
        {
            foreach (var ns in source.Schema.Keys)
            {
                if (!combined.Namespaces.TryGetValue(ns, out var space))
                {
                    space = new CombinedNamespace();
                    combined.Namespaces[ns] = space;
                }

                space.Owners.Add(source.Name);
                var namespaceNode = source.Schema.Get(ns)!;
                foreach (var section in namespaceNode.Keys)
                {
                    if (!space.Sections.TryGetValue(section, out var items))
                    {
                        items = new Dictionary<string, CombinedItem>(StringComparer.Ordinal);
                        space.Sections[section] = items;
                    }

                    var sectionNode = namespaceNode.Get(section)!;
                    foreach (var name in sectionNode.Keys)
                    {
                        var node = sectionNode.Get(name)!;
                        if (!items.TryGetValue(name, out var existing))
                        {
                            items[name] = new CombinedItem(node, source.Name);
                        }
                        else if (StructuralEquality.AreEqual(existing.Node, node))
                        {
                            existing.Owners.Add(source.Name);
                        }
                        else
                        {
                            diagnostics.Add(Diag.Error(
                                MergeCodes.SchemaConflict,
                                $"The {Describe(section)} '{name}' of namespace '{ns}' is defined differently in '{existing.Owners[0]}' and '{source.Name}'.",
                                new[] { existing.Owners[0], source.Name },
                                Diag.Pointer(ns, section, name)));
                        }
                    }
                }
            }
        }

        return combined;
    }

    private static string Describe(string section) => section switch
    {
        "entityTypes" => "entity type",
        "commonTypes" => "common type",
        "actions" => "action",
        _ => "item of section '" + section + "'",
    };
}

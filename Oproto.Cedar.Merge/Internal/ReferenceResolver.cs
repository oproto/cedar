namespace Oproto.Cedar.Merge.Internal;

/// <summary>
/// Stage 3: every type reference of the combined schema must resolve. A name with <c>::</c> splits at the last
/// <c>::</c> into namespace and local name. A name without it is local to the namespace that contains the reference.
/// </summary>
internal static class ReferenceResolver
{
    private static readonly HashSet<string> BuiltInTypes = new HashSet<string>(StringComparer.Ordinal)
    {
        "String", "Long", "Boolean", "Set", "Record", "Entity", "Extension", "EntityOrCommon",
    };

    private static readonly HashSet<string> BuiltInNames = new HashSet<string>(StringComparer.Ordinal)
    {
        "String", "Long", "Boolean", "decimal", "ipaddr", "datetime", "duration",
    };
    private static bool IsBuiltInName(string name)
    {
        const string prefix = "__cedar::";
        var bare = name.StartsWith(prefix, StringComparison.Ordinal) ? name.Substring(prefix.Length) : name;
        return BuiltInNames.Contains(bare);
    }
    public static void Resolve(CombinedSchema schema, List<MergeDiagnostic> diagnostics)
    {
        foreach (var ns in schema.SortedNamespaces)
        {
            var space = schema.Namespaces[ns];
            foreach (var pair in Sorted(space, "entityTypes"))
            {
                var path = Diag.Pointer(ns, "entityTypes", pair.Key);
                var entity = pair.Value;
                CheckNameArray(schema, ns, entity.Node.Get("memberOfTypes"), path + "/memberOfTypes", entity, diagnostics);
                Walk(schema, ns, entity.Node.Get("shape"), path + "/shape", entity, diagnostics);
                Walk(schema, ns, entity.Node.Get("tags"), path + "/tags", entity, diagnostics);
            }

            foreach (var pair in Sorted(space, "commonTypes"))
            {
                Walk(schema, ns, pair.Value.Node, Diag.Pointer(ns, "commonTypes", pair.Key), pair.Value, diagnostics);
            }

            foreach (var pair in Sorted(space, "actions"))
            {
                var applies = pair.Value.Node.Get("appliesTo");
                if (applies == null || !applies.IsObject)
                {
                    continue;
                }

                var path = Diag.Pointer(ns, "actions", pair.Key) + "/appliesTo";
                CheckNameArray(schema, ns, applies.Get("principalTypes"), path + "/principalTypes", pair.Value, diagnostics);
                CheckNameArray(schema, ns, applies.Get("resourceTypes"), path + "/resourceTypes", pair.Value, diagnostics);
                Walk(schema, ns, applies.Get("context"), path + "/context", pair.Value, diagnostics);
            }
        }
    }

    private static IEnumerable<KeyValuePair<string, CombinedItem>> Sorted(CombinedNamespace space, string section)
    {
        if (!space.Sections.TryGetValue(section, out var items))
        {
            return Array.Empty<KeyValuePair<string, CombinedItem>>();
        }

        return items.OrderBy(p => p.Key, StringComparer.Ordinal);
    }

    private static void CheckNameArray(
        CombinedSchema schema,
        string ns,
        JNode? array,
        string path,
        CombinedItem owner,
        List<MergeDiagnostic> diagnostics)
    {
        if (array == null || !array.IsArray)
        {
            return;
        }

        for (var i = 0; i < array.Items.Count; i++)
        {
            var item = array.Items[i];
            if (item.IsString)
            {
                CheckName(schema, ns, item.Text!, entityOnly: true, path + "/" + i, owner, diagnostics);
            }
        }
    }

    private static void Walk(
        CombinedSchema schema,
        string ns,
        JNode? type,
        string path,
        CombinedItem owner,
        List<MergeDiagnostic> diagnostics)
    {
        if (type == null || !type.IsObject)
        {
            return;
        }

        var kind = type.Get("type");
        if (kind == null || !kind.IsString)
        {
            return;
        }

        switch (kind.Text)
        {
            case "Set":
                Walk(schema, ns, type.Get("element"), path + "/element", owner, diagnostics);
                break;
            case "Record":
                var attributes = type.Get("attributes");
                if (attributes != null && attributes.IsObject)
                {
                    foreach (var name in attributes.Keys)
                    {
                        Walk(schema, ns, attributes.Get(name), path + "/attributes/" + Diag.Escape(name), owner, diagnostics);
                    }
                }

                break;
            case "Entity":
            case "EntityOrCommon":
                var reference = type.Get("name");
                if (reference != null && reference.IsString)
                {
                    CheckName(schema, ns, reference.Text!, kind.Text == "Entity", path + "/name", owner, diagnostics);
                }

                break;
            default:
                if (!BuiltInTypes.Contains(kind.Text!))
                {
                    CheckName(schema, ns, kind.Text!, entityOnly: false, path + "/type", owner, diagnostics);
                }

                break;
        }
    }

    private static void CheckName(
        CombinedSchema schema,
        string containingNamespace,
        string name,
        bool entityOnly,
        string path,
        CombinedItem owner,
        List<MergeDiagnostic> diagnostics)
    {
        if (!entityOnly && IsBuiltInName(name))
        {
            return;
        }
        Split(name, containingNamespace, out var ns, out var local);
        var found = schema.Find(ns, "entityTypes", local) != null
            || (!entityOnly && schema.Find(ns, "commonTypes", local) != null);
        if (found)
        {
            return;
        }

        var expected = entityOnly ? "an entity type" : "an entity type or a common type";
        diagnostics.Add(Diag.Error(
            MergeCodes.UnresolvedReference,
            $"The reference '{name}' does not resolve to {expected}: no source defines '{Diag.QualifiedName(ns, local)}'.",
            owner.Owners.ToArray(),
            path));
    }

    /// <summary>Splits a type name at its last "::". Without one, the name is local to <paramref name="defaultNamespace"/>.</summary>
    public static void Split(string name, string defaultNamespace, out string ns, out string local)
    {
        var index = name.LastIndexOf("::", StringComparison.Ordinal);
        if (index < 0)
        {
            ns = defaultNamespace;
            local = name;
        }
        else
        {
            ns = name.Substring(0, index);
            local = name.Substring(index + 2);
        }
    }
}

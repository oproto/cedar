namespace Oproto.Cedar.Merge.Internal;

/// <summary>One source after parsing and layout checks.</summary>
internal sealed class LoadedSource
{
    public LoadedSource(FragmentSource source, JNode schema, JNode externals, JNode? policies)
    {
        Source = source;
        Schema = schema;
        Externals = externals;
        Policies = policies;
    }

    public FragmentSource Source { get; }

    public string Name => Source.Name;

    public JNode Schema { get; }

    public JNode Externals { get; }

    public JNode? Policies { get; }

    public string ExternalsNamespace => Externals.Get("namespace")?.Text ?? string.Empty;

    public string? PoliciesNamespace => Policies?.Get("namespace")?.Text;
}

/// <summary>Stage 1: parse every file, check <c>formatVersion</c>, the layout and the <c>assembly</c> member.</summary>
internal static class SourceLoader
{
    public static List<LoadedSource> Load(IReadOnlyList<FragmentSource> sources, List<MergeDiagnostic> diagnostics)
    {
        var loaded = new List<LoadedSource>();
        foreach (var source in sources)
        {
            var before = diagnostics.Count;
            var schema = Parse(source.SchemaJson, "schema", source.Name, diagnostics);
            var externals = Parse(source.ExternalsJson, "externals", source.Name, diagnostics);
            JNode? policies = null;
            if (source.PoliciesJson != null)
            {
                policies = Parse(source.PoliciesJson, "policies", source.Name, diagnostics);
            }

            if (schema != null)
            {
                CheckSchemaLayout(schema, source.Name, diagnostics);
            }

            if (externals != null && CheckHeader(externals, "externals", source, diagnostics))
            {
                CheckExternalsLayout(externals, source.Name, diagnostics);
            }

            if (policies != null && CheckHeader(policies, "policies", source, diagnostics))
            {
                CheckPoliciesLayout(policies, source.Name, diagnostics);
            }

            if (diagnostics.Count == before || diagnostics.Skip(before).All(d => d.Severity == MergeSeverity.Warning))
            {
                loaded.Add(new LoadedSource(source, schema!, externals!, policies));
            }
        }

        return loaded;
    }

    private static JNode? Parse(string json, string label, string source, List<MergeDiagnostic> diagnostics)
    {
        try
        {
            return JsonReader.Parse(json);
        }
        catch (FragmentFormatException exception)
        {
            diagnostics.Add(Diag.Error(
                MergeCodes.InvalidJson,
                $"The {label} file of source '{source}' is not valid JSON: {exception.Message}",
                new[] { source },
                null));
            return null;
        }
    }

    private static void Layout(List<MergeDiagnostic> diagnostics, string source, string label, string path, string problem) =>
        diagnostics.Add(Diag.Error(
            MergeCodes.InvalidLayout,
            $"The {label} file of source '{source}' has an unexpected layout: {problem}",
            new[] { source },
            path));

    private static void CheckSchemaLayout(JNode root, string source, List<MergeDiagnostic> diagnostics)
    {
        if (!root.IsObject)
        {
            Layout(diagnostics, source, "schema", string.Empty, "the top level must be an object of namespaces.");
            return;
        }

        foreach (var ns in root.Keys)
        {
            var namespaceNode = root.Get(ns)!;
            if (!namespaceNode.IsObject)
            {
                Layout(diagnostics, source, "schema", Diag.Pointer(ns), $"the namespace '{ns}' must be an object.");
                continue;
            }

            foreach (var section in namespaceNode.Keys)
            {
                var sectionNode = namespaceNode.Get(section)!;
                if (!sectionNode.IsObject)
                {
                    Layout(diagnostics, source, "schema", Diag.Pointer(ns, section), $"the section '{section}' must be an object.");
                    continue;
                }

                if (!IsKnownSection(section))
                {
                    continue;
                }

                foreach (var item in sectionNode.Keys)
                {
                    if (!sectionNode.Get(item)!.IsObject)
                    {
                        Layout(diagnostics, source, "schema", Diag.Pointer(ns, section, item), $"'{item}' in '{section}' must be an object.");
                    }
                }
            }
        }
    }

    private static bool IsKnownSection(string section) =>
        section == "commonTypes" || section == "entityTypes" || section == "actions";

    // Returns false when formatVersion or the root is wrong, so the layout of that file is not checked.
    private static bool CheckHeader(JNode root, string label, FragmentSource source, List<MergeDiagnostic> diagnostics)
    {
        if (!root.IsObject)
        {
            Layout(diagnostics, source.Name, label, string.Empty, "the top level must be an object.");
            return false;
        }

        var version = root.Get("formatVersion");
        if (version == null || version.Kind != JKind.Number || version.Text != "1")
        {
            var found = version == null
                ? "it is missing"
                : $"it is {JsonTextWriter.Serialize(version, compact: true, sortKeys: false)}";
            diagnostics.Add(Diag.Error(
                MergeCodes.UnsupportedFormatVersion,
                $"The {label} file of source '{source.Name}' must have \"formatVersion\": 1, but {found}.",
                new[] { source.Name },
                "/formatVersion"));
            return false;
        }

        var assembly = root.Get("assembly");
        if (assembly != null)
        {
            if (!assembly.IsString)
            {
                Layout(diagnostics, source.Name, label, "/assembly", "'assembly' must be a string.");
                return false;
            }

            if (source.AssemblyName != null && !string.Equals(assembly.Text, source.AssemblyName, StringComparison.Ordinal))
            {
                diagnostics.Add(Diag.Warning(
                    MergeCodes.AssemblyMismatch,
                    $"The {label} file of source '{source.Name}' says it was written for assembly '{assembly.Text}', but the file is named after '{source.AssemblyName}'.",
                    new[] { source.Name },
                    "/assembly"));
            }
        }

        var ns = root.Get("namespace");
        if (ns == null || !ns.IsString)
        {
            Layout(diagnostics, source.Name, label, "/namespace", "'namespace' must be a string.");
            return false;
        }

        return true;
    }

    private static void CheckExternalsLayout(JNode root, string source, List<MergeDiagnostic> diagnostics)
    {
        var list = root.Get("externalTypes");
        if (list == null || !list.IsArray)
        {
            Layout(diagnostics, source, "externals", "/externalTypes", "'externalTypes' must be an array.");
            return;
        }

        for (var i = 0; i < list.Items.Count; i++)
        {
            var entry = list.Items[i];
            var path = "/externalTypes/" + i;
            if (!entry.IsObject)
            {
                Layout(diagnostics, source, "externals", path, "an entry must be an object.");
                continue;
            }

            var name = entry.Get("name");
            if (name == null || !name.IsString)
            {
                Layout(diagnostics, source, "externals", path + "/name", "'name' must be a string.");
            }

            var attributes = entry.Get("attributes");
            if (attributes != null)
            {
                if (!attributes.IsObject)
                {
                    Layout(diagnostics, source, "externals", path + "/attributes", "'attributes' must be an object.");
                    continue;
                }

                foreach (var key in attributes.Keys)
                {
                    if (!attributes.Get(key)!.IsObject)
                    {
                        Layout(diagnostics, source, "externals", path + "/attributes/" + Diag.Escape(key), "an attribute must be a type object.");
                    }
                }
            }
        }
    }

    private static void CheckPoliciesLayout(JNode root, string source, List<MergeDiagnostic> diagnostics)
    {
        var list = root.Get("policies");
        if (list == null || !list.IsArray)
        {
            Layout(diagnostics, source, "policies", "/policies", "'policies' must be an array.");
            return;
        }

        for (var i = 0; i < list.Items.Count; i++)
        {
            var entry = list.Items[i];
            var path = "/policies/" + i;
            if (!entry.IsObject)
            {
                Layout(diagnostics, source, "policies", path, "an entry must be an object.");
                continue;
            }

            foreach (var member in new[] { "name", "kind", "statement" })
            {
                var value = entry.Get(member);
                if (value == null || !value.IsString)
                {
                    Layout(diagnostics, source, "policies", path + "/" + member, $"'{member}' must be a string.");
                }
            }

            var description = entry.Get("description");
            if (description != null && !description.IsString)
            {
                Layout(diagnostics, source, "policies", path + "/description", "'description' must be a string.");
            }
        }
    }
}

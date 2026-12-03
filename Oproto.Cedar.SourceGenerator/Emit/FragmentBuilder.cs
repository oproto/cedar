using Microsoft.CodeAnalysis;
using Oproto.Cedar.SourceGenerator.Diagnostics;
using Oproto.Cedar.SourceGenerator.Model;

namespace Oproto.Cedar.SourceGenerator.Emit;

/// <summary>
/// Combines the declarations of a project into the two output documents: the Cedar JSON schema fragment, which
/// <c>cedar validate</c> reads as is, and the file of external references, which only the merge tool reads.
/// Everything is sorted ordinally, so the output does not depend on the order the compiler visits files in.
/// </summary>
internal static class FragmentBuilder
{
    public static FragmentResult Build(
        EquatableArray<CedarTypeModel> entities,
        EquatableArray<CedarTypeModel> records,
        EquatableArray<CedarTypeModel> externals,
        NamespaceInfo namespaceInfo)
    {
        var all = new List<CedarTypeModel>();
        all.AddRange(entities);
        all.AddRange(records);
        all.AddRange(externals);

        // Nothing declared: no output and no diagnostic, whether or not a namespace is declared.
        if (all.Count == 0)
        {
            return FragmentResult.Empty;
        }

        var diagnostics = new List<DiagnosticInfo>();
        foreach (var model in all)
        {
            diagnostics.AddRange(model.Diagnostics);
        }

        // CEDAR001: reported once, on the first Cedar type. There is no fallback namespace; the empty string below only
        // lets the remaining checks run, so that one build reports as many problems as possible.
        var ns = namespaceInfo.Name ?? string.Empty;
        if (namespaceInfo.Name is null)
        {
            var first = all.OrderBy(model => model.Location, LocationComparer).First();
            diagnostics.Add(DiagnosticInfo.Create(Descriptors.MissingNamespace, first.Location));
        }

        CheckDuplicateNames(all, ns, diagnostics);
        var stringForms = new SortedSet<string>(StringComparer.Ordinal);
        var parents = ResolveMemberOf(entities, externals, ns, diagnostics, stringForms);
        CheckRecordCycles(records, diagnostics);

        var ordered = diagnostics
            .Distinct()
            .OrderBy(diagnostic => diagnostic.Location, LocationComparer)
            .ThenBy(diagnostic => diagnostic.Descriptor.Id, StringComparer.Ordinal)
            .ThenBy(diagnostic => string.Join("|", diagnostic.Arguments), StringComparer.Ordinal)
            .ToArray();

        // A fragment with an error must not look usable.
        if (ordered.Any(diagnostic => diagnostic.Descriptor.DefaultSeverity == DiagnosticSeverity.Error))
        {
            return new FragmentResult(new EquatableArray<DiagnosticInfo>(ordered), null, null, null);
        }

        return new FragmentResult(
            new EquatableArray<DiagnosticInfo>(ordered),
            ns,
            WriteSchema(ns, entities, records, parents),
            WriteExternals(ns, externals, stringForms));
    }

    /// <summary><c>Billing::Invoice</c>. With an empty namespace the name is returned as is.</summary>
    public static string Qualify(string ns, string name) => ns.Length == 0 ? name : ns + "::" + name;

    /// <summary>A fully qualified Cedar name: at least two segments separated by <c>::</c>, each a Cedar identifier.</summary>
    public static bool IsValidQualifiedName(string value)
    {
        var segments = value.Split(new[] { "::" }, StringSplitOptions.None);
        if (segments.Length < 2)
        {
            return false;
        }

        foreach (var segment in segments)
        {
            if (segment.Length == 0 || !IsIdentifierStart(segment[0]))
            {
                return false;
            }

            foreach (var c in segment)
            {
                if (!IsIdentifierStart(c) && !(c >= '0' && c <= '9'))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool IsIdentifierStart(char c) => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || c == '_';

    private static readonly Comparer<LocationInfo?> LocationComparer = Comparer<LocationInfo?>.Create(LocationInfo.Compare);

    // ---- checks that need every declaration ---------------------------------------------------------------------

    // CEDAR006: entities, records and stubs share one name space, by fully qualified name.
    private static void CheckDuplicateNames(List<CedarTypeModel> all, string ns, List<DiagnosticInfo> diagnostics)
    {
        var groups = new Dictionary<string, List<CedarTypeModel>>(StringComparer.Ordinal);
        foreach (var model in all)
        {
            var name = model.Kind == CedarTypeKind.External ? model.Name : Qualify(ns, model.Name);
            if (!groups.TryGetValue(name, out var group))
            {
                group = new List<CedarTypeModel>();
                groups[name] = group;
            }

            group.Add(model);
        }

        foreach (var pair in groups)
        {
            if (pair.Value.Count < 2)
            {
                continue;
            }

            // The first declaration by file path and position is the original. Every later one is reported.
            var declarations = pair.Value.OrderBy(model => model.Location, LocationComparer).ToList();
            for (var i = 1; i < declarations.Count; i++)
            {
                diagnostics.Add(DiagnosticInfo.Create(Descriptors.DuplicateName, declarations[i].Location, "Cedar type name", pair.Key, string.Empty));
            }
        }
    }

    // CEDAR005: MemberOf must name a local entity, a local stub or a valid fully qualified string.
    private static Dictionary<string, string> ResolveMemberOf(
        EquatableArray<CedarTypeModel> entities,
        EquatableArray<CedarTypeModel> externals,
        string ns,
        List<DiagnosticInfo> diagnostics,
        SortedSet<string> stringForms)
    {
        var entitiesByKey = new Dictionary<string, CedarTypeModel>(StringComparer.Ordinal);
        foreach (var entity in entities)
        {
            entitiesByKey[entity.TypeKey] = entity;
        }

        var stubsByKey = new Dictionary<string, CedarTypeModel>(StringComparer.Ordinal);
        foreach (var stub in externals)
        {
            stubsByKey[stub.TypeKey] = stub;
        }

        var parents = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entity in entities)
        {
            var memberOf = entity.MemberOf;
            if (memberOf is null)
            {
                continue;
            }

            string? parent = null;
            switch (memberOf.Kind)
            {
                case MemberOfKind.Type:
                    if (entitiesByKey.TryGetValue(memberOf.Key, out var parentEntity))
                    {
                        parent = Qualify(ns, parentEntity.Name);
                    }
                    else if (stubsByKey.TryGetValue(memberOf.Key, out var parentStub))
                    {
                        parent = parentStub.Name;
                    }

                    break;
                case MemberOfKind.Text:
                    if (IsValidQualifiedName(memberOf.Key))
                    {
                        parent = memberOf.Key;
                        stringForms.Add(parent);
                    }

                    break;
            }

            if (parent is null)
            {
                diagnostics.Add(DiagnosticInfo.Create(Descriptors.InvalidMemberOf, memberOf.Location, entity.Name, memberOf.Display));
            }
            else
            {
                parents[entity.TypeKey] = parent;
            }
        }

        return parents;
    }

    // CEDAR002 (recursive record): Cedar rejects a cycle between common types. An inline record that contains itself is
    // caught while the type is mapped. This finds the cycles that run through [CedarRecord] references.
    private static void CheckRecordCycles(EquatableArray<CedarTypeModel> records, List<DiagnosticInfo> diagnostics)
    {
        var byName = new Dictionary<string, CedarTypeModel>(StringComparer.Ordinal);
        foreach (var record in records.OrderBy(model => model.Location, LocationComparer))
        {
            if (!byName.ContainsKey(record.Name))
            {
                byName[record.Name] = record;
            }
        }

        // 1 while the record is on the current path, 2 once it is done.
        var state = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var name in byName.Keys.OrderBy(name => name, StringComparer.Ordinal))
        {
            if (!state.ContainsKey(name))
            {
                Visit(byName[name], byName, state, diagnostics);
            }
        }
    }

    private static void Visit(CedarTypeModel record, Dictionary<string, CedarTypeModel> byName, Dictionary<string, int> state, List<DiagnosticInfo> diagnostics)
    {
        state[record.Name] = 1;
        foreach (var attribute in record.Attributes.OrderBy(attribute => attribute.Name, StringComparer.Ordinal))
        {
            foreach (var target in CommonReferences(attribute.Type))
            {
                if (!byName.TryGetValue(target, out var next))
                {
                    continue;
                }

                if (!state.TryGetValue(target, out var targetState))
                {
                    Visit(next, byName, state, diagnostics);
                }
                else if (targetState == 1)
                {
                    diagnostics.Add(DiagnosticInfo.Create(
                        Descriptors.UnsupportedType,
                        attribute.Location,
                        attribute.Name,
                        "'" + target + "' makes record '" + record.Name + "' contain itself, and a record cannot be recursive"));
                }
            }
        }

        state[record.Name] = 2;
    }

    private static IEnumerable<string> CommonReferences(CedarTypeExpr type)
    {
        switch (type)
        {
            case CommonRefExpr common:
                yield return common.Name;
                break;
            case SetTypeExpr set:
                foreach (var name in CommonReferences(set.Element))
                {
                    yield return name;
                }

                break;
            case RecordTypeExpr record:
                foreach (var attribute in record.Attributes)
                {
                    foreach (var name in CommonReferences(attribute.Type))
                    {
                        yield return name;
                    }
                }

                break;
        }
    }

    // ---- JSON ---------------------------------------------------------------------------------------------------

    private static string WriteSchema(
        string ns,
        EquatableArray<CedarTypeModel> entities,
        EquatableArray<CedarTypeModel> records,
        Dictionary<string, string> parents)
    {
        var writer = new CedarJsonWriter();
        writer.StartObject();
        writer.WritePropertyName(ns);
        writer.StartObject();

        if (!records.IsEmpty)
        {
            writer.WritePropertyName("commonTypes");
            writer.StartObject();
            foreach (var record in records.OrderBy(model => model.Name, StringComparer.Ordinal))
            {
                writer.WritePropertyName(record.Name);
                WriteRecord(writer, ns, record.Attributes);
            }

            writer.EndObject();
        }

        writer.WritePropertyName("entityTypes");
        writer.StartObject();
        foreach (var entity in entities.OrderBy(model => model.Name, StringComparer.Ordinal))
        {
            writer.WritePropertyName(entity.Name);
            writer.StartObject();

            // memberOfTypes is written on the child only. A parent knows nothing about its children.
            if (parents.TryGetValue(entity.TypeKey, out var parent))
            {
                writer.WritePropertyName("memberOfTypes");
                writer.StartArray();
                writer.WriteString(parent);
                writer.EndArray();
            }

            writer.WritePropertyName("shape");
            WriteRecord(writer, ns, entity.Attributes);
            writer.EndObject();
        }

        writer.EndObject();

        // Cedar requires "actions" in every namespace. Actions are not generated yet.
        writer.WritePropertyName("actions");
        writer.StartObject();
        writer.EndObject();

        writer.EndObject();
        writer.EndObject();
        return writer.ToString();
    }

    // The external references go in a separate file because the Cedar CLI rejects unknown keys in a schema namespace.
    private static string WriteExternals(string ns, EquatableArray<CedarTypeModel> externals, SortedSet<string> stringForms)
    {
        var entries = new List<KeyValuePair<string, CedarTypeModel?>>();
        var stubNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var stub in externals)
        {
            stubNames.Add(stub.Name);
            entries.Add(new KeyValuePair<string, CedarTypeModel?>(stub.Name, stub));
        }

        // A string-form MemberOf names an external type too, unless a stub already does.
        foreach (var name in stringForms)
        {
            if (!stubNames.Contains(name))
            {
                entries.Add(new KeyValuePair<string, CedarTypeModel?>(name, null));
            }
        }

        entries.Sort((left, right) => string.CompareOrdinal(left.Key, right.Key));

        var writer = new CedarJsonWriter();
        writer.StartObject();
        writer.WriteString("namespace", ns);
        writer.WritePropertyName("externalTypes");
        writer.StartArray();
        foreach (var entry in entries)
        {
            writer.StartObject();
            writer.WriteString("name", entry.Key);
            if (entry.Value is { } stub && !stub.Attributes.IsEmpty)
            {
                WriteAttributes(writer, ns, stub.Attributes);
            }

            writer.EndObject();
        }

        writer.EndArray();
        writer.EndObject();
        return writer.ToString();
    }

    private static void WriteRecord(CedarJsonWriter writer, string ns, EquatableArray<AttributeModel> attributes)
    {
        writer.StartObject();
        writer.WriteString("type", "Record");
        WriteAttributes(writer, ns, attributes);
        writer.EndObject();
    }

    private static void WriteAttributes(CedarJsonWriter writer, string ns, EquatableArray<AttributeModel> attributes)
    {
        writer.WritePropertyName("attributes");
        writer.StartObject();
        foreach (var attribute in attributes.OrderBy(model => model.Name, StringComparer.Ordinal))
        {
            writer.WritePropertyName(attribute.Name);
            writer.StartObject();
            WriteTypeMembers(writer, ns, attribute.Type);
            if (!attribute.Required)
            {
                writer.WriteBoolean("required", false);
            }

            writer.EndObject();
        }

        writer.EndObject();
    }

    // The members of a type object, in the order type, then name, element or attributes.
    private static void WriteTypeMembers(CedarJsonWriter writer, string ns, CedarTypeExpr type)
    {
        switch (type)
        {
            case PrimitiveTypeExpr primitive:
                writer.WriteString("type", primitive.Name);
                break;
            case ExtensionTypeExpr extension:
                writer.WriteString("type", "Extension");
                writer.WriteString("name", extension.Name);
                break;
            case SetTypeExpr set:
                writer.WriteString("type", "Set");
                writer.WritePropertyName("element");
                writer.StartObject();
                WriteTypeMembers(writer, ns, set.Element);
                writer.EndObject();
                break;
            case EntityRefExpr entity:
                writer.WriteString("type", "Entity");
                writer.WriteString("name", entity.IsLocal ? Qualify(ns, entity.Name) : entity.Name);
                break;
            case CommonRefExpr common:
                writer.WriteString("type", Qualify(ns, common.Name));
                break;
            case RecordTypeExpr record:
                writer.WriteString("type", "Record");
                WriteAttributes(writer, ns, record.Attributes);
                break;
        }
    }
}

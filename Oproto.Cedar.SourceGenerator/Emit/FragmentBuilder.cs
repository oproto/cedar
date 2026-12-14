using Microsoft.CodeAnalysis;
using Oproto.Cedar.SourceGenerator.Diagnostics;
using Oproto.Cedar.SourceGenerator.Model;

namespace Oproto.Cedar.SourceGenerator.Emit;

/// <summary>
/// Combines the declarations of a project into the output documents: the Cedar JSON schema fragment, which
/// <c>cedar validate</c> reads as is, the file of external references, which only the merge tool reads, and, when the project
/// declares policies, the policy manifest with the Cedar text of every policy.
/// Everything is sorted ordinally, so the output does not depend on the order the compiler visits files in.
/// </summary>
internal static class FragmentBuilder
{
    public static FragmentResult Build(
        EquatableArray<CedarTypeModel> entities,
        EquatableArray<CedarTypeModel> records,
        EquatableArray<CedarTypeModel> externals,
        EquatableArray<ActionContainerModel> containers,
        EquatableArray<PolicyModel> policies,
        NamespaceInfo namespaceInfo)
    {
        var all = new List<CedarTypeModel>();
        all.AddRange(entities);
        all.AddRange(records);
        all.AddRange(externals);

        // Nothing declared: no output and no diagnostic, whether or not a namespace is declared.
        if (all.Count == 0 && containers.IsEmpty && policies.IsEmpty)
        {
            return FragmentResult.Empty;
        }

        var diagnostics = new List<DiagnosticInfo>();
        foreach (var model in all)
        {
            diagnostics.AddRange(model.Diagnostics);
        }

        var actions = new List<ActionModel>();
        foreach (var container in containers)
        {
            diagnostics.AddRange(container.Diagnostics);
            actions.AddRange(container.Actions);
        }

        foreach (var policy in policies)
        {
            diagnostics.AddRange(policy.Diagnostics);
        }

        // CEDAR001: reported once, on the first Cedar declaration. There is no fallback namespace; the empty string below only
        // lets the remaining checks run, so that one build reports as many problems as possible.
        var ns = namespaceInfo.Name ?? string.Empty;
        if (namespaceInfo.Name is null)
        {
            var locations = all.Select(model => model.Location)
                .Concat(containers.Select(container => container.Location))
                .Concat(policies.Select(policy => policy.Location));
            diagnostics.Add(DiagnosticInfo.Create(Descriptors.MissingNamespace, locations.OrderBy(location => location, LocationComparer).First()));
        }

        // CEDAR014: the override of the generated namespace must be a valid C# namespace. Without an override it is derived from the
        // assembly name, which always gives a valid one.
        var generatedNamespace = namespaceInfo.GeneratedNamespaceOverride ?? GeneratedNamespaceRules.Default(namespaceInfo.AssemblyName);
        if (namespaceInfo.GeneratedNamespaceOverride is not null && !GeneratedNamespaceRules.IsValidNamespace(namespaceInfo.GeneratedNamespaceOverride))
        {
            diagnostics.Add(DiagnosticInfo.Create(Descriptors.InvalidGeneratedNamespace, null, namespaceInfo.GeneratedNamespaceOverride));
        }

        CheckDuplicateNames(all, ns, diagnostics);
        CheckDuplicateActions(actions, containers, diagnostics);
        CheckTypeNameConstants(entities, records, externals, ns, diagnostics);
        CheckDuplicatePolicies(policies, diagnostics);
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
            return new FragmentResult(new EquatableArray<DiagnosticInfo>(ordered), null, null, null, default, null, null, null);
        }

        var sortedActions = actions.OrderBy(action => action.Name, StringComparer.Ordinal).ToList();
        return new FragmentResult(
            new EquatableArray<DiagnosticInfo>(ordered),
            ns,
            WriteSchema(ns, entities, records, parents, sortedActions),
            WriteExternals(ns, namespaceInfo.AssemblyName, externals, stringForms),
            // The source positions are not part of the result, so moving a declaration does not generate the constants again.
            sortedActions.Select(action => action with { Location = null }).ToEquatableArray(),
            policies.IsEmpty ? null : WritePolicies(ns, namespaceInfo.AssemblyName, policies),
            all.Count == 0 ? null : BuildTypeNames(entities, records, externals, ns),
            generatedNamespace);
    }

    // The members of a nested class are sorted by name, ordinally, like the actions.
    private static TypeNamesModel BuildTypeNames(
        EquatableArray<CedarTypeModel> entities,
        EquatableArray<CedarTypeModel> records,
        EquatableArray<CedarTypeModel> externals,
        string ns)
    {
        return new TypeNamesModel(
            Qualify(ns, CedarNames.ActionEntityType),
            EntityConstants(entities, externals, ns).Select(entry => entry.Entry).OrderBy(entry => entry.MemberName, StringComparer.Ordinal).ToEquatableArray(),
            CommonConstants(records, ns).Select(entry => entry.Entry).OrderBy(entry => entry.MemberName, StringComparer.Ordinal).ToEquatableArray());
    }

    // A local type is named by its C# simple name. A stub is named by its declared name with the separators replaced,
    // because a stub 'Identity::User' and a local 'User' are both valid. A stub whose name is not a qualified Cedar name has no
    // usable constant (the member would be empty or not an identifier), so it is left out. The name is not checked elsewhere.
    private static IEnumerable<(TypeNameEntry Entry, LocationInfo? Location)> EntityConstants(
        EquatableArray<CedarTypeModel> entities,
        EquatableArray<CedarTypeModel> externals,
        string ns)
    {
        foreach (var entity in entities)
        {
            yield return (new TypeNameEntry(entity.Name, Qualify(ns, entity.Name)), entity.Location);
        }
        foreach (var stub in externals)
        {
            if (!IsValidQualifiedName(stub.Name))
            {
                continue;
            }
            yield return (new TypeNameEntry(stub.Name.Replace("::", "_"), stub.Name), stub.Location);
        }
    }

    private static IEnumerable<(TypeNameEntry Entry, LocationInfo? Location)> CommonConstants(EquatableArray<CedarTypeModel> records, string ns)
    {
        foreach (var record in records)
        {
            yield return (new TypeNameEntry(record.Name, Qualify(ns, record.Name)), record.Location);
        }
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

    // CEDAR006: the actions of a project share one name space, and the types that carry [CedarActions] must have distinct
    // simple names, because the generated constants are nested classes of one class.
    private static void CheckDuplicateActions(List<ActionModel> actions, EquatableArray<ActionContainerModel> containers, List<DiagnosticInfo> diagnostics)
    {
        foreach (var group in actions.GroupBy(action => action.Name, StringComparer.Ordinal))
        {
            // The first declaration by file path and position is the original. Every later one is reported.
            foreach (var action in group.OrderBy(action => action.Location, LocationComparer).Skip(1))
            {
                diagnostics.Add(DiagnosticInfo.Create(Descriptors.DuplicateName, action.Location, "Action name", group.Key, string.Empty));
            }
        }
        foreach (var group in containers.GroupBy(container => container.Name, StringComparer.Ordinal))
        {
            foreach (var container in group.OrderBy(container => container.Location, LocationComparer).Skip(1))
            {
                diagnostics.Add(DiagnosticInfo.Create(Descriptors.DuplicateName, container.Location, "Action container name", group.Key, string.Empty));
            }
        }
    }
    // CEDAR006: the generated type name constants are members of two nested classes. Two members with one name in a class, and
    // a member named like its class (CS0542 in the consumer), are errors. A type that is declared twice is reported by
    // CheckDuplicateNames already, so a repeated qualified name is not reported again here.
    private static void CheckTypeNameConstants(
        EquatableArray<CedarTypeModel> entities,
        EquatableArray<CedarTypeModel> records,
        EquatableArray<CedarTypeModel> externals,
        string ns,
        List<DiagnosticInfo> diagnostics)
    {
        CheckTypeNameClass(EntityConstants(entities, externals, ns), CedarNames.EntitiesClass, "Entity type constant name", diagnostics);
        CheckTypeNameClass(CommonConstants(records, ns), CedarNames.CommonTypesClass, "Common type constant name", diagnostics);
    }

    private static void CheckTypeNameClass(
        IEnumerable<(TypeNameEntry Entry, LocationInfo? Location)> constants,
        string className,
        string kind,
        List<DiagnosticInfo> diagnostics)
    {
        foreach (var group in constants.GroupBy(constant => constant.Entry.MemberName, StringComparer.Ordinal))
        {
            // The first declaration by file path and position is the original. Every later one with another value is reported.
            var distinct = group
                .OrderBy(constant => constant.Location, LocationComparer)
                .GroupBy(constant => constant.Entry.QualifiedName, StringComparer.Ordinal)
                .Select(sameValue => sameValue.First())
                .ToList();
            if (group.Key == className)
            {
                foreach (var constant in distinct)
                {
                    diagnostics.Add(DiagnosticInfo.Create(Descriptors.DuplicateName, constant.Location, kind, group.Key, " (a constant cannot have the name of its class)"));
                }
                continue;
            }
            foreach (var constant in distinct.Skip(1))
            {
                diagnostics.Add(DiagnosticInfo.Create(Descriptors.DuplicateName, constant.Location, kind, group.Key, string.Empty));
            }
        }
    }

    // CEDAR006: the policies of a project share one name space, separate from the type names and the action names.
    private static void CheckDuplicatePolicies(EquatableArray<PolicyModel> policies, List<DiagnosticInfo> diagnostics)
    {
        foreach (var group in policies.GroupBy(policy => policy.Name, StringComparer.Ordinal))
        {
            // The first declaration by file path and position is the original. Every later one is reported.
            foreach (var policy in group.OrderBy(policy => policy.Location, LocationComparer).Skip(1))
            {
                diagnostics.Add(DiagnosticInfo.Create(Descriptors.DuplicateName, policy.Location, "Policy name", group.Key, string.Empty));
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
        Dictionary<string, string> parents,
        List<ActionModel> actions)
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

        // Cedar requires "actions" in every namespace. appliesTo always has both type lists, because the Cedar CLI rejects a
        // missing list and accepts an empty one. The context is written only when the action declares one.
        writer.WritePropertyName("actions");
        writer.StartObject();
        foreach (var action in actions)
        {
            writer.WritePropertyName(action.Name);
            writer.StartObject();
            writer.WritePropertyName("appliesTo");
            writer.StartObject();
            WriteEntityTypes(writer, "principalTypes", ns, action.Principals);
            WriteEntityTypes(writer, "resourceTypes", ns, action.Resources);
            if (action.Context is { } context)
            {
                writer.WritePropertyName("context");
                writer.StartObject();
                writer.WriteString("type", Qualify(ns, context.Name));
                writer.EndObject();
            }
            writer.EndObject();
            writer.EndObject();
        }
        writer.EndObject();

        writer.EndObject();
        writer.EndObject();
        return writer.ToString();
    }

    private static void WriteEntityTypes(CedarJsonWriter writer, string name, string ns, IEnumerable<EntityRefExpr> entities)
    {
        writer.WritePropertyName(name);
        writer.StartArray();
        // Distinct by the written name, sorted ordinally like every other list of the output.
        foreach (var written in entities
            .Select(entity => entity.IsLocal ? Qualify(ns, entity.Name) : entity.Name)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(written => written, StringComparer.Ordinal))
        {
            writer.WriteString(written);
        }
        writer.EndArray();
    }
    // The policy manifest goes in a third file. It carries the Cedar text of every policy and the name that the text does not,
    // because a name is not written into the statement as an annotation.
    private static string WritePolicies(string ns, string assemblyName, EquatableArray<PolicyModel> policies)
    {
        var writer = new CedarJsonWriter();
        writer.StartObject();
        writer.WriteInteger("formatVersion", 1);
        writer.WriteString("assembly", assemblyName);
        writer.WriteString("namespace", ns);
        writer.WritePropertyName("policies");
        writer.StartArray();
        foreach (var policy in policies.OrderBy(model => model.Name, StringComparer.Ordinal))
        {
            writer.StartObject();
            writer.WriteString("name", policy.Name);
            writer.WriteString("kind", policy.IsTemplate ? "template" : "static");
            if (policy.Description is not null)
            {
                writer.WriteString("description", policy.Description);
            }

            writer.WriteString("statement", policy.Statement ?? string.Empty);
            writer.EndObject();
        }

        writer.EndArray();
        writer.EndObject();
        return writer.ToString();
    }

    // The external references go in a separate file because the Cedar CLI rejects unknown keys in a schema namespace.
    private static string WriteExternals(string ns, string assemblyName, EquatableArray<CedarTypeModel> externals, SortedSet<string> stringForms)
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
        writer.WriteInteger("formatVersion", 1);
        writer.WriteString("assembly", assemblyName);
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

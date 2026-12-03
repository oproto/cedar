namespace Oproto.Cedar.Merge.Internal;

/// <summary>
/// Stage 4: every stub of an externals file must name an entity type that the combined schema defines, and each
/// attribute that the stub declares must match the owner's inline record shape.
/// </summary>
internal static class StubChecker
{
    public static void Check(IReadOnlyList<LoadedSource> sources, CombinedSchema schema, List<MergeDiagnostic> diagnostics)
    {
        foreach (var source in sources)
        {
            var list = source.Externals.Get("externalTypes")!;
            foreach (var stub in list.Items)
            {
                var name = stub.Get("name")!.Text!;
                ReferenceResolver.Split(name, string.Empty, out var ns, out var local);
                var owner = schema.Find(ns, "entityTypes", local);
                var typePath = Diag.Pointer(ns, "entityTypes", local);
                if (owner == null)
                {
                    diagnostics.Add(Diag.Error(
                        MergeCodes.UnresolvedStub,
                        $"The stub '{name}' of source '{source.Name}' has no definition: no source defines the entity type '{Diag.QualifiedName(ns, local)}'.",
                        new[] { source.Name },
                        typePath));
                    continue;
                }

                var attributes = stub.Get("attributes");
                if (attributes == null)
                {
                    continue;
                }

                var ownerAttributes = OwnerAttributes(owner.Node);
                foreach (var attribute in attributes.Keys)
                {
                    var declared = attributes.Get(attribute)!;
                    var attributePath = typePath + "/shape/attributes/" + Diag.Escape(attribute);
                    var problem = Compare(declared, ownerAttributes?.Get(attribute), ownerAttributes != null);
                    if (problem != null)
                    {
                        var sourceNames = new List<string> { source.Name };
                        sourceNames.AddRange(owner.Owners.Where(o => o != source.Name));
                        diagnostics.Add(Diag.Error(
                            MergeCodes.StubAttributeMismatch,
                            $"The stub '{name}' of source '{source.Name}' declares attribute '{attribute}', but {problem} in the definition of '{Diag.QualifiedName(ns, local)}' (owner: {string.Join(", ", owner.Owners)}).",
                            sourceNames,
                            attributePath));
                    }
                }
            }
        }
    }

    // The attributes object of an inline Record shape, or null when the shape is absent or not an inline record.
    private static JNode? OwnerAttributes(JNode entity)
    {
        var shape = entity.Get("shape");
        if (shape == null || !shape.IsObject)
        {
            return null;
        }

        var kind = shape.Get("type");
        if (kind == null || kind.Text != "Record" || !kind.IsString)
        {
            return null;
        }

        var attributes = shape.Get("attributes");
        return attributes != null && attributes.IsObject ? attributes : null;
    }

    private static string? Compare(JNode declared, JNode? actual, bool ownerHasShape)
    {
        if (!ownerHasShape || actual == null)
        {
            return "the attribute is missing";
        }

        if (!StructuralEquality.AreEqual(declared.WithoutMember("required"), actual.WithoutMember("required")))
        {
            return "its type differs";
        }

        if (IsRequired(declared) != IsRequired(actual))
        {
            return IsRequired(declared)
                ? "its required flag differs (the stub says required, the owner says optional)"
                : "its required flag differs (the stub says optional, the owner says required)";
        }

        return null;
    }

    private static bool IsRequired(JNode type)
    {
        var required = type.Get("required");
        return required == null || required.Kind != JKind.Bool || required.Boolean;
    }
}

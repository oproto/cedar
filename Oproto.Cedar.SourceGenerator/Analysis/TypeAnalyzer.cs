using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Oproto.Cedar.SourceGenerator.Diagnostics;
using Oproto.Cedar.SourceGenerator.Model;

namespace Oproto.Cedar.SourceGenerator.Analysis;

/// <summary>
/// Turns the declarations found by the incremental pipeline into value-equatable models. The checks that need
/// only one declaration (CEDAR002, CEDAR003, CEDAR004, attribute names of CEDAR006) run here. The checks that need
/// all declarations (CEDAR001, CEDAR005, type names of CEDAR006) run when the pipeline combines the models.
/// </summary>
internal static class TypeAnalyzer
{
    public static CedarTypeModel? AnalyzeEntity(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken) =>
        Analyze(CedarTypeKind.Entity, context, cancellationToken);

    public static CedarTypeModel? AnalyzeRecord(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken) =>
        Analyze(CedarTypeKind.Record, context, cancellationToken);

    public static CedarTypeModel? AnalyzeExternal(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken) =>
        Analyze(CedarTypeKind.External, context, cancellationToken);

    /// <summary>
    /// Reads <c>[assembly: CedarNamespace("...")]</c>. The result has a null name when the attribute is missing.
    /// <paramref name="generatedNamespace"/> is the value of the MSBuild property <c>CedarGeneratedNamespace</c>, if any.
    /// </summary>
    public static NamespaceInfo ReadNamespace(Compilation compilation, string? generatedNamespace, CancellationToken cancellationToken)
    {
        var configured = string.IsNullOrWhiteSpace(generatedNamespace) ? null : generatedNamespace!.Trim();
        foreach (var data in compilation.Assembly.GetAttributes())
        {
            if (!TypeMapper.IsCedarAttribute(data, TypeMapper.CedarNamespaceName))
            {
                continue;
            }

            var name = data.ConstructorArguments.Length == 1 ? data.ConstructorArguments[0].Value as string : null;
            return new NamespaceInfo(name, compilation.AssemblyName ?? string.Empty, configured);
        }

        return new NamespaceInfo(null, compilation.AssemblyName ?? string.Empty, configured);
    }

    private static CedarTypeModel? Analyze(CedarTypeKind kind, GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
    {
        // The attributes can only be put on a class or a struct, but the syntax predicate accepts every type declaration.
        if (context.TargetSymbol is not INamedTypeSymbol type
            || context.TargetNode is not TypeDeclarationSyntax declaration
            || (type.TypeKind != TypeKind.Class && type.TypeKind != TypeKind.Struct)
            || context.Attributes.IsDefaultOrEmpty)
        {
            return null;
        }

        var attribute = context.Attributes[0];
        var diagnostics = new List<DiagnosticInfo>();
        var mapper = new TypeMapper(context.SemanticModel.Compilation.Assembly, diagnostics);
        var attributes = mapper.ReadAttributes(type, flatten: kind != CedarTypeKind.External);

        var name = type.Name;
        MemberOfInfo? memberOf = null;
        if (kind == CedarTypeKind.Entity)
        {
            memberOf = ReadMemberOf(attribute, declaration, cancellationToken);
            CheckFrom(attribute, type, context.SemanticModel.Compilation.Assembly, diagnostics);
        }
        else if (kind == CedarTypeKind.External)
        {
            name = TypeMapper.ReadExternalName(attribute);
        }

        return new CedarTypeModel(
            kind,
            TypeMapper.TypeKey(type),
            name,
            LocationInfo.From(declaration.Identifier.GetLocation()),
            memberOf,
            attributes,
            diagnostics.ToEquatableArray());
    }

    // MemberOf is an object property: typeof(X), a string, or something invalid such as a number. Nothing is checked here
    // beyond its shape, because whether a type is a local entity or stub is only known once all declarations are combined.
    private static MemberOfInfo? ReadMemberOf(AttributeData attribute, TypeDeclarationSyntax declaration, CancellationToken cancellationToken)
    {
        foreach (var argument in attribute.NamedArguments)
        {
            if (argument.Key != "MemberOf")
            {
                continue;
            }

            var syntax = attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken);
            var location = LocationInfo.From((syntax ?? declaration).GetLocation());
            var constant = argument.Value;
            switch (constant.Kind)
            {
                case TypedConstantKind.Type when constant.Value is ITypeSymbol target:
                    return new MemberOfInfo(MemberOfKind.Type, TypeMapper.TypeKey(target), TypeMapper.Display(target), location);
                case TypedConstantKind.Primitive when constant.Value is string text:
                    return new MemberOfInfo(MemberOfKind.Text, text, text, location);
                case TypedConstantKind.Primitive when constant.Value is null:
                    // MemberOf = null declares nothing.
                    return null;
                default:
                    return new MemberOfInfo(MemberOfKind.Invalid, string.Empty, Describe(constant), location);
            }
        }

        return null;
    }

    private static string Describe(TypedConstant constant) =>
        constant.Kind == TypedConstantKind.Array ? "an array" : constant.Value?.ToString() ?? "null";

    // CEDAR004: every [CedarAttribute] property, declared or inherited, must exist on the model, with the same type.
    private static void CheckFrom(AttributeData attribute, INamedTypeSymbol type, IAssemblySymbol assembly, List<DiagnosticInfo> diagnostics)
    {
        ITypeSymbol? model = null;
        foreach (var argument in attribute.NamedArguments)
        {
            if (argument.Key == "From" && argument.Value.Kind == TypedConstantKind.Type)
            {
                model = argument.Value.Value as ITypeSymbol;
            }
        }

        // An unresolved type is already a compiler error.
        if (model is null || model.TypeKind == TypeKind.Error)
        {
            return;
        }

        var modelName = TypeMapper.Display(model);
        // A base class that cannot be read is reported by ReadAttributes.
        foreach (var exported in TypeMapper.GetExportedProperties(type, assembly, flatten: true, out _))
        {
            var property = exported.Symbol;
            var linked = FindProperty(model, property.Name);
            string? reason = null;
            if (linked is null)
            {
                reason = "the model has no property with this name";
            }
            else if (!SymbolEqualityComparer.Default.Equals(property.Type, linked.Type))
            {
                // The default comparer ignores nullable annotations of reference types, so string and string? match.
                reason = "the model property has type '" + TypeMapper.Display(linked.Type) + "' but this property has type '" + TypeMapper.Display(property.Type) + "'";
            }

            if (reason is not null)
            {
                diagnostics.Add(DiagnosticInfo.Create(Descriptors.FromLinkMismatch, exported.Location, property.Name, modelName, reason));
            }
        }
    }

    // The model property, found on the type or on one of its base types.
    private static IPropertySymbol? FindProperty(ITypeSymbol type, string name)
    {
        for (var current = type as INamedTypeSymbol; current is not null; current = current.BaseType)
        {
            foreach (var member in current.GetMembers(name))
            {
                if (member is IPropertySymbol property && !property.IsStatic)
                {
                    return property;
                }
            }
        }

        return null;
    }
}

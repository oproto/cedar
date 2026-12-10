using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Oproto.Cedar.SourceGenerator.Diagnostics;
using Oproto.Cedar.SourceGenerator.Model;
namespace Oproto.Cedar.SourceGenerator.Analysis;
/// <summary>
/// Reads the actions of a type that carries <c>[CedarActions]</c>. An action is a field that carries <c>[CedarAction]</c>:
/// a <c>const string</c> whose value is the Cedar action name, or a member of an enum whose name is the Cedar action name.
/// The checks that need one container (CEDAR008) run here. The checks that need all containers (CEDAR006) run when the
/// pipeline combines the models.
/// </summary>
internal static class ActionAnalyzer
{
    public static ActionContainerModel? Analyze(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
    {
        if (context.TargetSymbol is not INamedTypeSymbol type || context.Attributes.IsDefaultOrEmpty)
        {
            return null;
        }
        var assembly = context.SemanticModel.Compilation.Assembly;
        var diagnostics = new List<DiagnosticInfo>();
        var defaults = ReadTypes(context.Attributes[0], type.Name, assembly, diagnostics, cancellationToken);
        var actions = new List<ActionModel>();
        foreach (var member in type.GetMembers())
        {
            if (member is not IFieldSymbol field)
            {
                continue;
            }
            var data = TypeMapper.FindAttribute(field, CedarNames.ActionAttribute);
            if (data is null)
            {
                continue;
            }
            var location = LocationInfo.From(field.Locations.FirstOrDefault());
            if (!TryReadActionName(field, out var name, out var reason))
            {
                diagnostics.Add(DiagnosticInfo.Create(Descriptors.InvalidAction, location, field.Name, reason));
                continue;
            }
            // A value on the action overrides the default of the container.
            var own = ReadTypes(data, name, assembly, diagnostics, cancellationToken);
            actions.Add(new ActionModel(
                name,
                type.Name,
                field.Name,
                own.Principals.Length > 0 ? own.Principals : defaults.Principals,
                own.Resources.Length > 0 ? own.Resources : defaults.Resources,
                own.Context ?? defaults.Context,
                location));
        }
        return new ActionContainerModel(
            TypeMapper.TypeKey(type),
            type.Name,
            LocationInfo.From(type.Locations.FirstOrDefault()),
            actions.ToEquatableArray(),
            diagnostics.ToEquatableArray());
    }
    /// <summary>
    /// The Cedar action name of a field: the value of a <c>const string</c>, or the member name of an enum member.
    /// <paramref name="reason"/> says what is wrong when the result is false.
    /// </summary>
    public static bool TryReadActionName(IFieldSymbol field, out string name, out string reason)
    {
        name = string.Empty;
        reason = string.Empty;
        if (field.ContainingType.TypeKind == TypeKind.Enum)
        {
            name = field.Name;
            return true;
        }
        if (!field.IsConst || field.Type.SpecialType != SpecialType.System_String)
        {
            reason = "an action must be a const string field, or a member of an enum";
            return false;
        }
        if (field.ConstantValue is not string { Length: > 0 } value)
        {
            reason = "the action name is empty";
            return false;
        }
        name = value;
        return true;
    }
    /// <summary><see cref="TryReadActionName(IFieldSymbol, out string, out string)"/> for callers that need only the name.</summary>
    public static bool TryReadActionName(IFieldSymbol field, out string name) => TryReadActionName(field, out name, out _);

    /// <summary>
    /// The context type that an action declares: the <c>Context</c> of its own <c>[CedarAction]</c>, else the default of its
    /// container. Null when there is none. A typed policy needs the type to decide whether it can read the context.
    /// </summary>
    public static ITypeSymbol? ReadContextType(IFieldSymbol field) =>
        ReadContext(TypeMapper.FindAttribute(field, CedarNames.ActionAttribute))
        ?? ReadContext(TypeMapper.FindAttribute(field.ContainingType, CedarNames.ActionsAttribute));

    // A value that is missing or null declares nothing, and typeof(Missing) is a compiler error already.
    private static ITypeSymbol? ReadContext(AttributeData? attribute)
    {
        if (attribute is null)
        {
            return null;
        }

        foreach (var argument in attribute.NamedArguments)
        {
            if (argument.Key == CedarNames.ContextArgument
                && argument.Value.Kind == TypedConstantKind.Type
                && argument.Value.Value is ITypeSymbol { TypeKind: not TypeKind.Error } type)
            {
                return type;
            }
        }

        return null;
    }
    private readonly struct ActionTypes
    {
        public ActionTypes(EquatableArray<EntityRefExpr> principals, EquatableArray<EntityRefExpr> resources, CommonRefExpr? context)
        {
            Principals = principals;
            Resources = resources;
            Context = context;
        }
        public EquatableArray<EntityRefExpr> Principals { get; }
        public EquatableArray<EntityRefExpr> Resources { get; }
        public CommonRefExpr? Context { get; }
    }
    // Principal, Principals, Resource, Resources and Context of [CedarActions] or [CedarAction]. A value that is missing or null
    // declares nothing. A value that is not valid is reported on the attribute argument, once per attribute, with the given
    // subject. The singular and the plural of one side are mutually exclusive, and the lists are distinct.
    private static ActionTypes ReadTypes(
        AttributeData attribute,
        string subject,
        IAssemblySymbol assembly,
        List<DiagnosticInfo> diagnostics,
        CancellationToken cancellationToken)
    {
        var principals = new List<EntityRefExpr>();
        var resources = new List<EntityRefExpr>();
        var principalSingularSet = false;
        var resourceSingularSet = false;
        string? principalsArgument = null;
        string? resourcesArgument = null;
        CommonRefExpr? common = null;
        foreach (var argument in attribute.NamedArguments)
        {
            var key = argument.Key;
            if (key == CedarNames.PrincipalsArgument || key == CedarNames.ResourcesArgument)
            {
                // An array that is missing or null declares nothing. An empty array is set and declares nothing.
                if (argument.Value.Kind != TypedConstantKind.Array || argument.Value.IsNull)
                {
                    continue;
                }
                var isPrincipals = key == CedarNames.PrincipalsArgument;
                var target = isPrincipals ? principals : resources;
                if (isPrincipals)
                {
                    principalsArgument = key;
                }
                else
                {
                    resourcesArgument = key;
                }
                foreach (var element in argument.Value.Values)
                {
                    // typeof(Missing) is a compiler error already, and a null element declares nothing.
                    if (element.Kind != TypedConstantKind.Type || element.Value is not ITypeSymbol elementType || elementType.TypeKind == TypeKind.Error)
                    {
                        continue;
                    }
                    var entity = ResolveEntity(elementType, assembly);
                    if (entity is null)
                    {
                        diagnostics.Add(DiagnosticInfo.Create(Descriptors.InvalidAction, ArgumentLocation(attribute, key, cancellationToken), subject, NotEntity(elementType, isPrincipals ? CedarNames.PrincipalArgument : CedarNames.ResourceArgument)));
                    }
                    else if (!target.Contains(entity))
                    {
                        target.Add(entity);
                    }
                }
                continue;
            }
            if (key != CedarNames.PrincipalArgument && key != CedarNames.ResourceArgument && key != CedarNames.ContextArgument)
            {
                continue;
            }
            // typeof(Missing) is a compiler error already, and null declares nothing.
            if (argument.Value.Kind != TypedConstantKind.Type || argument.Value.Value is not ITypeSymbol type || type.TypeKind == TypeKind.Error)
            {
                continue;
            }
            string? reason;
            if (key == CedarNames.ContextArgument)
            {
                common = ResolveRecord(type, assembly);
                reason = common is null ? "'" + TypeMapper.Display(type) + "' is not a [CedarRecord] type of this project, so it cannot be the context" : null;
            }
            else
            {
                var entity = ResolveEntity(type, assembly);
                reason = entity is null ? NotEntity(type, key) : null;
                var isPrincipal = key == CedarNames.PrincipalArgument;
                if (isPrincipal)
                {
                    principalSingularSet = true;
                }
                else
                {
                    resourceSingularSet = true;
                }
                if (entity is not null && !(isPrincipal ? principals : resources).Contains(entity))
                {
                    (isPrincipal ? principals : resources).Add(entity);
                }
            }
            if (reason is not null)
            {
                diagnostics.Add(DiagnosticInfo.Create(Descriptors.InvalidAction, ArgumentLocation(attribute, key, cancellationToken), subject, reason));
            }
        }
        if (principalSingularSet && principalsArgument is not null)
        {
            diagnostics.Add(DiagnosticInfo.Create(Descriptors.InvalidAction, ArgumentLocation(attribute, principalsArgument, cancellationToken), subject, "Principal and Principals cannot both be set. Use Principals for several types."));
        }
        if (resourceSingularSet && resourcesArgument is not null)
        {
            diagnostics.Add(DiagnosticInfo.Create(Descriptors.InvalidAction, ArgumentLocation(attribute, resourcesArgument, cancellationToken), subject, "Resource and Resources cannot both be set. Use Resources for several types."));
        }
        return new ActionTypes(principals.ToEquatableArray(), resources.ToEquatableArray(), common);
    }
    private static string NotEntity(ITypeSymbol type, string side) =>
        "'" + TypeMapper.Display(type) + "' is not a [CedarEntity] or [CedarExternal] type of this project, so it cannot be the " + side.ToLowerInvariant() + " type";
    internal static bool IsLocal(ITypeSymbol type, IAssemblySymbol assembly) =>
        type is INamedTypeSymbol && SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, assembly);
    /// <summary>The entity reference for a <c>[CedarEntity]</c> or <c>[CedarExternal]</c> type of this project, or null for any other type.</summary>
    internal static EntityRefExpr? ResolveEntity(ITypeSymbol type, IAssemblySymbol assembly)
    {
        if (!IsLocal(type, assembly))
        {
            return null;
        }
        if (TypeMapper.FindAttribute(type, TypeMapper.CedarEntityName) is not null)
        {
            return new EntityRefExpr(type.Name, true);
        }
        if (TypeMapper.FindAttribute(type, TypeMapper.CedarExternalName) is { } external)
        {
            return new EntityRefExpr(TypeMapper.ReadExternalName(external), false);
        }
        return null;
    }
    private static CommonRefExpr? ResolveRecord(ITypeSymbol type, IAssemblySymbol assembly) =>
        IsLocal(type, assembly) && TypeMapper.FindAttribute(type, TypeMapper.CedarRecordName) is not null
            ? new CommonRefExpr(type.Name)
            : null;
    internal static LocationInfo? ArgumentLocation(AttributeData attribute, string argumentName, CancellationToken cancellationToken)
    {
        var syntax = attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken) as AttributeSyntax;
        if (syntax?.ArgumentList is not null)
        {
            foreach (var argument in syntax.ArgumentList.Arguments)
            {
                if (argument.NameEquals?.Name.Identifier.ValueText == argumentName)
                {
                    return LocationInfo.From(argument.GetLocation());
                }
            }
        }
        return LocationInfo.From(syntax?.GetLocation());
    }
}

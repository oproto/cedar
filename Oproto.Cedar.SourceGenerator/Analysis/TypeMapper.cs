using Microsoft.CodeAnalysis;
using Oproto.Cedar.SourceGenerator.Diagnostics;
using Oproto.Cedar.SourceGenerator.Model;

namespace Oproto.Cedar.SourceGenerator.Analysis;

/// <summary>A property that carries <c>[CedarAttribute]</c>, with its attribute data and source position.</summary>
internal readonly struct ExportedProperty
{
    public ExportedProperty(IPropertySymbol symbol, AttributeData data, LocationInfo? location)
    {
        Symbol = symbol;
        Data = data;
        Location = location;
    }

    public IPropertySymbol Symbol { get; }

    public AttributeData Data { get; }

    public LocationInfo? Location { get; }
}

/// <summary>A base class that the generator cannot read, and why.</summary>
internal sealed class BaseProblem
{
    public BaseProblem(INamedTypeSymbol baseType, string reason)
    {
        BaseType = baseType;
        Reason = reason;
    }
    public INamedTypeSymbol BaseType { get; }
    public string Reason { get; }
}
/// <summary>
/// Maps .NET property types to Cedar types. The mapping is exactly the table "Type mapping" in docs/design/README.md.
/// The generator does not reference Oproto.Cedar, so every Oproto.Cedar type, including the Ulid type, is matched by name.
/// </summary>
internal sealed class TypeMapper
{
    public const string CedarAttributeName = "CedarAttributeAttribute";
    public const string CedarEntityName = "CedarEntityAttribute";
    public const string CedarRecordName = "CedarRecordAttribute";
    public const string CedarExternalName = "CedarExternalAttribute";
    public const string CedarEnumName = "CedarEnumAttribute";
    public const string CedarNamespaceName = "CedarNamespaceAttribute";

    private const string AttributeNamespace = "Oproto.Cedar";

    // A type can contain itself through a collection (class Node : IEnumerable<Node>) or through an ever-growing
    // generic (class Box<T> { Box<Box<T>> Inner }). The depth limit ends the mapping instead of overflowing the stack.
    private const int MaxDepth = 32;

    private readonly IAssemblySymbol _assembly;
    private readonly List<DiagnosticInfo> _diagnostics;

    // The plain classes that are being expanded into inline records, as fully qualified names. This is the cycle guard.
    private readonly List<string> _expanding = new List<string>();
    private int _depth;

    public TypeMapper(IAssemblySymbol assembly, List<DiagnosticInfo> diagnostics)
    {
        _assembly = assembly;
        _diagnostics = diagnostics;
    }

    // ---- helpers shared with TypeAnalyzer ----------------------------------------------------------------------

    public static bool IsCedarAttribute(AttributeData data, string name) =>
        data.AttributeClass is { } attributeClass
        && attributeClass.Name == name
        && NamespaceName(attributeClass.ContainingNamespace) == AttributeNamespace;

    public static AttributeData? FindAttribute(ISymbol symbol, string name)
    {
        foreach (var data in symbol.GetAttributes())
        {
            if (IsCedarAttribute(data, name))
            {
                return data;
            }
        }

        return null;
    }

    public static string NamespaceName(INamespaceSymbol? symbol)
    {
        if (symbol is null || symbol.IsGlobalNamespace)
        {
            return string.Empty;
        }

        var parts = new Stack<string>();
        for (var current = symbol; current is not null && !current.IsGlobalNamespace; current = current.ContainingNamespace)
        {
            parts.Push(current.Name);
        }

        return string.Join(".", parts);
    }

    public static string TypeKey(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    public static string Display(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);

    /// <summary>The name of the enum member that a constant of an enum type holds, or null when there is none.</summary>
    public static string? EnumName(TypedConstant constant)
    {
        if (constant.Kind != TypedConstantKind.Enum || constant.Type is not INamedTypeSymbol enumType)
        {
            return null;
        }

        foreach (var member in enumType.GetMembers())
        {
            if (member is IFieldSymbol { HasConstantValue: true } field && Equals(field.ConstantValue, constant.Value))
            {
                return field.Name;
            }
        }

        return null;
    }

    public static string? ReadNamedString(AttributeData data, string name)
    {
        foreach (var argument in data.NamedArguments)
        {
            if (argument.Key == name && argument.Value.Value is string text)
            {
                return text;
            }
        }

        return null;
    }

    public static string? ReadNamedEnum(AttributeData data, string name)
    {
        foreach (var argument in data.NamedArguments)
        {
            if (argument.Key == name)
            {
                return EnumName(argument.Value);
            }
        }

        return null;
    }

    public static string ReadExternalName(AttributeData data) =>
        data.ConstructorArguments.Length > 0 && data.ConstructorArguments[0].Value is string name ? name : string.Empty;

    /// <summary>
    /// The instance properties that carry <c>[CedarAttribute]</c>, declared on the type or inherited from a base class of this
    /// project or of a referenced assembly, up to <c>object</c>. A base class needs no Cedar attribute. An overriding property counts once, and a property
    /// that hides another (<c>new</c>) counts as a second property. The order is the base-most class first, then source order
    /// within a class. With <paramref name="flatten"/> false only the properties declared on the type itself are returned.
    /// <paramref name="problem"/> is set when a base class cannot be read: the properties found so far are still returned.
    /// </summary>
    public static List<ExportedProperty> GetExportedProperties(INamedTypeSymbol type, IAssemblySymbol assembly, bool flatten, out BaseProblem? problem)
    {
        problem = null;
        var chain = new List<INamedTypeSymbol> { type };
        if (flatten)
        {
            for (var baseType = type.BaseType; baseType is not null && !IsRootType(baseType); baseType = baseType.BaseType)
            {
                if (baseType.TypeKind == TypeKind.Error)
                {
                    problem = new BaseProblem(baseType, "the base class could not be resolved");
                    break;
                }
                if (baseType.IsGenericType && HasMarkedProperty(baseType, includeBases: false))
                {
                    problem = new BaseProblem(baseType, "a generic base class with [CedarAttribute] properties is not supported");
                    break;
                }
                chain.Add(baseType);
            }
        }
        // From the most derived class up, so that an override found first decides which member is exported.
        var seen = new HashSet<IPropertySymbol>(SymbolEqualityComparer.Default);
        var perClass = new List<List<ExportedProperty>>();
        var typeLocation = LocationInfo.From(type.Locations.FirstOrDefault());
        foreach (var current in chain)
        {
            var found = new List<ExportedProperty>();
            var isLocal = SymbolEqualityComparer.Default.Equals(current.ContainingAssembly, assembly);
            foreach (var member in current.GetMembers())
            {
                if (member is not IPropertySymbol property || property.IsStatic || property.IsIndexer)
                {
                    continue;
                }
                if (!seen.Add(OriginalRoot(property)))
                {
                    continue;
                }
                var data = FindAttributeOnOverrides(property);
                if (data is null)
                {
                    continue;
                }
                // A property of a referenced assembly has no source position here, so its problems are reported on the derived type.
                found.Add(new ExportedProperty(property, data, isLocal ? LocationInfo.From(property.Locations.FirstOrDefault()) : typeLocation));
            }
            if (isLocal)
            {
                // Metadata keeps the declaration order, so only a class of this project needs the sort.
                found.Sort((left, right) => LocationInfo.Compare(left.Location, right.Location));
            }
            perClass.Add(found);
        }
        var result = new List<ExportedProperty>();
        for (var index = perClass.Count - 1; index >= 0; index--)
        {
            result.AddRange(perClass[index]);
        }
        return result;
    }

    /// <summary>The property that first declared a member, following <c>override</c> up. Properties that hide one another are different roots.</summary>
    public static IPropertySymbol OriginalRoot(IPropertySymbol property)
    {
        var current = property;
        while (current.OverriddenProperty is { } overridden)
        {
            current = overridden;
        }
        return current.OriginalDefinition;
    }

    /// <summary>Whether a property, or the property it overrides, carries <c>[CedarAttribute]</c>.</summary>
    public static bool IsMarked(IPropertySymbol property) => FindAttributeOnOverrides(property) is not null;

    // The attribute of a property, or of the property it overrides when the override carries none.
    private static AttributeData? FindAttributeOnOverrides(IPropertySymbol property)
    {
        for (var current = property; current is not null; current = current.OverriddenProperty)
        {
            var data = FindAttribute(current, CedarAttributeName);
            if (data is not null)
            {
                return data;
            }
        }
        return null;
    }

    private static bool IsRootType(INamedTypeSymbol type) =>
        type.SpecialType == SpecialType.System_Object || type.SpecialType == SpecialType.System_ValueType;

    // Whether the type declares a property with [CedarAttribute], and with includeBases a base class does.
    private static bool HasMarkedProperty(INamedTypeSymbol type, bool includeBases)
    {
        for (var current = type; current is not null && !IsRootType(current); current = includeBases ? current.BaseType : null)
        {
            foreach (var member in current.GetMembers())
            {
                if (member is IPropertySymbol property && !property.IsStatic && !property.IsIndexer && FindAttribute(property, CedarAttributeName) is not null)
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>Whether a type exports the properties of its base classes. A stub does not: only an entity or a record does.</summary>
    public static bool Flattens(INamedTypeSymbol type) =>
        FindAttribute(type, CedarExternalName) is null || FindAttribute(type, CedarEntityName) is not null;

    // ---- reading the attributes of a type -----------------------------------------------------------------------

    /// <summary>
    /// Maps every <c>[CedarAttribute]</c> property of a type. Problems are added to the diagnostics list given to the constructor.
    /// </summary>
    public EquatableArray<AttributeModel> ReadAttributes(INamedTypeSymbol type, bool flatten)
    {
        var attributes = new List<AttributeModel>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        var properties = GetExportedProperties(type, _assembly, flatten, out var problem);
        if (problem is not null)
        {
            _diagnostics.Add(BaseUnreadable(type, problem));
        }
        foreach (var exported in properties)
        {
            var property = exported.Symbol;
            var name = ReadNamedString(exported.Data, "Name") ?? property.Name;
            if (!names.Add(name))
            {
                var origin = SymbolEqualityComparer.Default.Equals(property.ContainingType, type)
                    ? string.Empty
                    : " (the property '" + property.Name + "' is declared on '" + property.ContainingType.Name + "')";
                _diagnostics.Add(DiagnosticInfo.Create(Descriptors.DuplicateName, exported.Location, "Attribute name", name, " in '" + type.Name + "'" + origin));
                continue;
            }

            var expression = MapProperty(exported, type);
            if (expression is null)
            {
                continue;
            }

            attributes.Add(new AttributeModel(name, expression, IsRequired(exported), exported.Location));
        }

        return new EquatableArray<AttributeModel>(attributes.ToArray());
    }

    /// <summary>CEDAR013 for a type whose base class cannot be read, reported on the type.</summary>
    public static DiagnosticInfo BaseUnreadable(INamedTypeSymbol type, BaseProblem problem) =>
        DiagnosticInfo.Create(Descriptors.BaseClassUnreadable, LocationInfo.From(type.Locations.FirstOrDefault()), Display(type), Display(problem.BaseType), problem.Reason);

    /// <summary>
    /// The Cedar type of a property that carries <c>[CedarAttribute]</c>, exactly as the schema writes it (a <c>Type</c> override
    /// included), or null when the property has no such attribute or no Cedar type. The problems found are added to the
    /// diagnostics list given to the constructor, so a caller that only reads the type passes a scratch list.
    /// </summary>
    public CedarTypeExpr? MapAttributeType(IPropertySymbol property)
    {
        var data = FindAttributeOnOverrides(property);
        return data is null ? null : MapProperty(new ExportedProperty(property, data, null), null);
    }

    private CedarTypeExpr? MapProperty(ExportedProperty exported, INamedTypeSymbol? owner)
    {
        // An explicit Type overrides the inferred type and skips the unsupported-type error.
        var overrideName = ReadNamedEnum(exported.Data, "Type");
        if (overrideName is not null && overrideName != "Inferred")
        {
            var overridden = FromOverride(overrideName);
            if (overridden is not null)
            {
                return overridden;
            }
        }

        var outcome = Map(exported.Symbol.Type);
        if (outcome.Type is not null)
        {
            return outcome.Type;
        }

        if (outcome.Reported)
        {
            return null;
        }
        if (outcome.Foreign && owner is not null && !IsLocal(exported.Symbol.ContainingType))
        {
            // A property that a base class of another assembly declares, whose type is a Cedar or Cedar-like type of another assembly.
            var reason = "the property '" + exported.Symbol.Name + "' has the type '" + Display(exported.Symbol.Type)
                + "', and reading record, entity and stub types from referenced assemblies is deferred. A base class of another assembly can share scalars, collections of them and enums";
            _diagnostics.Add(BaseUnreadable(owner, new BaseProblem(exported.Symbol.ContainingType, reason)));
            return null;
        }
        if (outcome.MissingEnumRepresentation)
        {
            _diagnostics.Add(DiagnosticInfo.Create(Descriptors.EnumRepresentationMissing, exported.Location, outcome.Detail, exported.Symbol.Name));
        }
        else if (outcome.NoCedarProperties)
        {
            _diagnostics.Add(DiagnosticInfo.Create(Descriptors.NoCedarProperties, exported.Location, exported.Symbol.Name, outcome.Detail));
        }
        else
        {
            _diagnostics.Add(DiagnosticInfo.Create(Descriptors.UnsupportedType, exported.Location, exported.Symbol.Name, outcome.Detail));
        }

        return null;
    }

    private static CedarTypeExpr? FromOverride(string name)
    {
        switch (name)
        {
            case "String":
                return new PrimitiveTypeExpr("String");
            case "Long":
                return new PrimitiveTypeExpr("Long");
            case "Boolean":
                return new PrimitiveTypeExpr("Boolean");
            case "Decimal":
                return new ExtensionTypeExpr("decimal");
            case "Datetime":
                return new ExtensionTypeExpr("datetime");
            case "Duration":
                return new ExtensionTypeExpr("duration");
            case "IpAddr":
                return new ExtensionTypeExpr("ipaddr");
            default:
                return null;
        }
    }

    // A nullable property is optional unless Presence says otherwise.
    private static bool IsRequired(ExportedProperty exported)
    {
        var presence = ReadNamedEnum(exported.Data, "Presence");
        if (presence == "Required")
        {
            return true;
        }

        if (presence == "Optional")
        {
            return false;
        }

        var type = exported.Symbol.Type;
        var nullable = type.NullableAnnotation == NullableAnnotation.Annotated
            || type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
        return !nullable;
    }

    // ---- the type mapping table ---------------------------------------------------------------------------------

    private MapOutcome Map(ITypeSymbol type)
    {
        if (_depth >= MaxDepth)
        {
            return MapOutcome.Unsupported(type, "is nested too deeply, or contains itself");
        }

        _depth++;
        try
        {
            return MapCore(type);
        }
        finally
        {
            _depth--;
        }
    }

    private MapOutcome MapCore(ITypeSymbol type)
    {
        type = Unwrap(type);
        if (type.TypeKind == TypeKind.Error)
        {
            return MapOutcome.Unsupported(type, "could not be resolved");
        }

        if (type is IArrayTypeSymbol array)
        {
            return array.Rank == 1
                ? MapSet(array.ElementType)
                : MapOutcome.Unsupported(type, "is a multidimensional array, which is not supported");
        }

        if (type.TypeKind == TypeKind.Enum)
        {
            return MapEnum(type);
        }

        switch (type.SpecialType)
        {
            case SpecialType.System_String:
            case SpecialType.System_Char:
                return MapOutcome.Ok(new PrimitiveTypeExpr("String"));
            case SpecialType.System_Boolean:
                return MapOutcome.Ok(new PrimitiveTypeExpr("Boolean"));
            case SpecialType.System_Int32:
            case SpecialType.System_Int64:
            case SpecialType.System_Int16:
            case SpecialType.System_Byte:
            case SpecialType.System_UInt32:
                return MapOutcome.Ok(new PrimitiveTypeExpr("Long"));
            case SpecialType.System_UInt64:
                return MapOutcome.Unsupported(type, "is not supported because it can overflow Long");
            case SpecialType.System_Single:
            case SpecialType.System_Double:
                return MapOutcome.Unsupported(type, "is not supported because Cedar has no floating point type");
            case SpecialType.System_Decimal:
                return MapOutcome.Ok(new ExtensionTypeExpr("decimal"));
            case SpecialType.System_DateTime:
                return MapOutcome.Ok(new ExtensionTypeExpr("datetime"));
        }

        if (type.ContainingType is null)
        {
            var ns = NamespaceName(type.ContainingNamespace);
            var fullName = ns.Length == 0 ? type.Name : ns + "." + type.Name;
            switch (fullName)
            {
                // Ulid is matched by name, like the Oproto.FluentDynamoDb generator does, so there is no package dependency.
                case "Ulid":
                case "System.Ulid":
                case "System.Guid":
                    return MapOutcome.Ok(new PrimitiveTypeExpr("String"));
                case "System.DateTimeOffset":
                case "System.DateOnly":
                    return MapOutcome.Ok(new ExtensionTypeExpr("datetime"));
                case "System.TimeSpan":
                    return MapOutcome.Ok(new ExtensionTypeExpr("duration"));
                case "System.Net.IPAddress":
                    return MapOutcome.Ok(new ExtensionTypeExpr("ipaddr"));
            }
        }

        if (type is INamedTypeSymbol named)
        {
            var cedarType = MapCedarType(named);
            if (cedarType is not null)
            {
                return cedarType.Value;
            }

            if (IsDictionary(named))
            {
                return MapOutcome.Unsupported(type, "is a dictionary, which is not supported");
            }

            var element = FindElementType(named, out var ambiguous);
            if (ambiguous)
            {
                return MapOutcome.Unsupported(type, "implements IEnumerable<T> for more than one T");
            }

            if (element is not null)
            {
                return MapSet(element);
            }

            if (IsLocal(named) && (named.TypeKind == TypeKind.Class || named.TypeKind == TypeKind.Struct))
            {
                return MapInlineRecord(named);
            }

            if (!IsLocal(named) && (named.TypeKind == TypeKind.Class || named.TypeKind == TypeKind.Struct) && HasMarkedProperty(named, includeBases: true))
            {
                return MapOutcome.UnsupportedForeign(type, "is a class of another assembly with [CedarAttribute] properties, and Cedar attributes of referenced assemblies are not read");
            }
        }

        return MapOutcome.Unsupported(type, "is not in the type mapping table");
    }

    private static ITypeSymbol Unwrap(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol named
            && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
            && named.TypeArguments.Length == 1)
        {
            return named.TypeArguments[0];
        }

        return type;
    }

    private MapOutcome MapSet(ITypeSymbol element)
    {
        var inner = Map(element);
        return inner.Type is null ? inner : MapOutcome.Ok(new SetTypeExpr(inner.Type));
    }

    private static MapOutcome MapEnum(ITypeSymbol type)
    {
        var representation = EnumRepresentation(type);
        if (representation is not null)
        {
            return MapOutcome.Ok(new PrimitiveTypeExpr(representation));
        }

        return MapOutcome.MissingEnum(type);
    }

    /// <summary>The Cedar type that <c>[CedarEnum]</c> gives an enum, <c>String</c> or <c>Long</c>, or null when the enum has none.</summary>
    public static string? EnumRepresentation(ITypeSymbol type)
    {
        var data = FindAttribute(type, CedarEnumName);
        if (data is not null && data.ConstructorArguments.Length == 1)
        {
            var representation = EnumName(data.ConstructorArguments[0]);
            if (representation == "String" || representation == "Long")
            {
                return representation;
            }
        }

        return null;
    }

    // A type that carries a Cedar attribute: an entity or stub becomes an Entity reference, a record a common type reference.
    private MapOutcome? MapCedarType(INamedTypeSymbol type)
    {
        var entity = FindAttribute(type, CedarEntityName);
        var external = entity is null ? FindAttribute(type, CedarExternalName) : null;
        var record = entity is null && external is null ? FindAttribute(type, CedarRecordName) : null;
        if (entity is null && external is null && record is null)
        {
            return null;
        }

        if (!IsLocal(type))
        {
            return MapOutcome.UnsupportedForeign(type, "is a Cedar type of another assembly, and Cedar attributes of referenced assemblies are not read");
        }

        if (entity is not null)
        {
            return MapOutcome.Ok(new EntityRefExpr(type.Name, true));
        }

        if (external is not null)
        {
            return MapOutcome.Ok(new EntityRefExpr(ReadExternalName(external), false));
        }

        return MapOutcome.Ok(new CommonRefExpr(type.Name));
    }

    // Any other class or struct of this project becomes an inline record of its [CedarAttribute] properties.
    // A type without such a property is an error (CEDAR007): [CedarRecord] is the way to declare an empty record.
    private MapOutcome MapInlineRecord(INamedTypeSymbol type)
    {
        var exported = GetExportedProperties(type, _assembly, flatten: true, out var problem);
        if (problem is not null)
        {
            _diagnostics.Add(BaseUnreadable(type, problem));
            return MapOutcome.AlreadyReported();
        }
        if (exported.Count == 0)
        {
            return MapOutcome.NoProperties(type);
        }
        var key = TypeKey(type);
        if (_expanding.Contains(key))
        {
            return MapOutcome.Unsupported(type, "contains itself, and a record cannot be recursive");
        }

        _expanding.Add(key);
        try
        {
            return MapOutcome.Ok(new RecordTypeExpr(ReadAttributes(type, flatten: true)));
        }
        finally
        {
            _expanding.RemoveAt(_expanding.Count - 1);
        }
    }

    // Only types declared in the current compilation count as local entities, records and stubs.
    private bool IsLocal(INamedTypeSymbol type) => SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, _assembly);

    private static bool IsDictionary(INamedTypeSymbol type)
    {
        if (IsDictionaryInterface(type))
        {
            return true;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (IsDictionaryInterface(contract))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsDictionaryInterface(INamedTypeSymbol type) =>
        type.IsGenericType
        && type.ContainingType is null
        && (type.Name == "IDictionary" || type.Name == "IReadOnlyDictionary")
        && NamespaceName(type.ContainingNamespace) == "System.Collections.Generic";

    private static bool IsEnumerableOfT(INamedTypeSymbol type) =>
        type.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T;

    // The T of IEnumerable<T> for the type itself or one of its interfaces. More than one distinct T is ambiguous.
    private static ITypeSymbol? FindElementType(INamedTypeSymbol type, out bool ambiguous)
    {
        ambiguous = false;
        ITypeSymbol? element = null;
        if (IsEnumerableOfT(type))
        {
            element = type.TypeArguments[0];
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (!IsEnumerableOfT(contract))
            {
                continue;
            }

            var argument = contract.TypeArguments[0];
            if (element is null)
            {
                element = argument;
            }
            else if (!SymbolEqualityComparer.Default.Equals(element, argument))
            {
                ambiguous = true;
            }
        }

        return element;
    }

    /// <summary>The result of mapping one type: a Cedar type, or the reason it has none.</summary>
    private readonly struct MapOutcome
    {
        private MapOutcome(CedarTypeExpr? type, bool missingEnumRepresentation, bool noCedarProperties, string detail, bool reported = false, bool foreign = false)
        {
            Reported = reported;
            Foreign = foreign;
            Type = type;
            MissingEnumRepresentation = missingEnumRepresentation;
            NoCedarProperties = noCedarProperties;
            Detail = detail;
        }
        public CedarTypeExpr? Type { get; }
        /// <summary>True when the problem was already added to the diagnostics, so the caller adds no further one.</summary>
        public bool Reported { get; }
        /// <summary>True when the type is a record, entity, stub or record-like class of another assembly, which is not read yet.</summary>
        public bool Foreign { get; }
        public bool MissingEnumRepresentation { get; }
        public bool NoCedarProperties { get; }
        /// <summary>For an unsupported type the reason, for a missing enum representation or a type without Cedar properties the type name.</summary>
        public string Detail { get; }
        public static MapOutcome Ok(CedarTypeExpr type) => new MapOutcome(type, false, false, string.Empty);

        public static MapOutcome Unsupported(ITypeSymbol type, string reason) => new MapOutcome(null, false, false, "'" + Display(type) + "' " + reason);

        public static MapOutcome UnsupportedForeign(ITypeSymbol type, string reason) => new MapOutcome(null, false, false, "'" + Display(type) + "' " + reason, foreign: true);

        public static MapOutcome MissingEnum(ITypeSymbol type) => new MapOutcome(null, true, false, Display(type));
        public static MapOutcome AlreadyReported() => new MapOutcome(null, false, false, string.Empty, reported: true);
        public static MapOutcome NoProperties(ITypeSymbol type) => new MapOutcome(null, false, true, Display(type));
    }
}

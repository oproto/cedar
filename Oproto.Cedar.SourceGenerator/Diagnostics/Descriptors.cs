using Microsoft.CodeAnalysis;

namespace Oproto.Cedar.SourceGenerator.Diagnostics;

/// <summary>
/// The diagnostics the generator reports. All of them are errors: a fragment with any of these problems
/// would be incomplete or invalid, so the generator emits no fragment while one exists.
/// Keep the IDs in sync with AnalyzerReleases.Unshipped.md and docs/schema/diagnostics.md.
/// </summary>
internal static class Descriptors
{
    private const string Category = "Oproto.Cedar";

    // The documentation page has one heading per ID, so the lower-case ID is the anchor.
    private const string HelpLinkBase = "https://github.com/oproto/cedar/blob/main/docs/schema/diagnostics.md#";

    public static readonly DiagnosticDescriptor MissingNamespace = new DiagnosticDescriptor(
        id: "CEDAR001",
        title: "Cedar namespace is missing",
        messageFormat: "This assembly declares Cedar types but no [assembly: CedarNamespace(...)] attribute",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Declare the Cedar namespace of the project with [assembly: CedarNamespace(\"Name\")]. The generator does not fall back to the C# namespace or to an empty namespace.",
        helpLinkUri: HelpLinkBase + "cedar001");

    public static readonly DiagnosticDescriptor UnsupportedType = new DiagnosticDescriptor(
        id: "CEDAR002",
        title: "Attribute type has no Cedar mapping",
        messageFormat: "Property '{0}' cannot be mapped to a Cedar type: {1}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Only the types in the type mapping table are supported. Change the property type or set the Type property of [CedarAttribute].",
        helpLinkUri: HelpLinkBase + "cedar002");

    public static readonly DiagnosticDescriptor EnumRepresentationMissing = new DiagnosticDescriptor(
        id: "CEDAR003",
        title: "Enum representation is missing",
        messageFormat: "Enum '{0}' used by property '{1}' needs a [CedarEnum] attribute that declares whether it is a Cedar String or a Long",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "An enum used as a Cedar attribute type must declare its representation with [CedarEnum(CedarEnumRepresentation.String)] or [CedarEnum(CedarEnumRepresentation.Long)].",
        helpLinkUri: HelpLinkBase + "cedar003");

    public static readonly DiagnosticDescriptor FromLinkMismatch = new DiagnosticDescriptor(
        id: "CEDAR004",
        title: "Property does not match the linked model",
        messageFormat: "Property '{0}' does not match model '{1}': {2}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "The type named by From must have a property with the same name and the same type for every [CedarAttribute] property of the entity.",
        helpLinkUri: HelpLinkBase + "cedar004");

    public static readonly DiagnosticDescriptor InvalidMemberOf = new DiagnosticDescriptor(
        id: "CEDAR005",
        title: "MemberOf is not a valid parent type",
        messageFormat: "MemberOf '{1}' of entity '{0}' is not a Cedar entity or external type of this project or a fully qualified Cedar name",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "MemberOf accepts typeof(...) of a [CedarEntity] or [CedarExternal] type declared in this project, or a fully qualified Cedar name such as \"Identity::Tenant\".",
        helpLinkUri: HelpLinkBase + "cedar005");

    public static readonly DiagnosticDescriptor DuplicateName = new DiagnosticDescriptor(
        id: "CEDAR006",
        title: "Cedar name is declared more than once",
        messageFormat: "{0} '{1}' is declared more than once{2}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Entity, record and external types share one name space per project, and the attributes of one type must have distinct names. So must the action names, the types that carry [CedarActions], the policy names and the type constant names in the generated CedarTypeNames, each in a name space of its own.",
        helpLinkUri: HelpLinkBase + "cedar006");

    public static readonly DiagnosticDescriptor NoCedarProperties = new DiagnosticDescriptor(
        id: "CEDAR007",
        title: "Attribute type has no Cedar properties",
        messageFormat: "Property '{0}' has type '{1}', which has no [CedarAttribute] property and would map to an empty Cedar record. Mark properties of '{1}' with [CedarAttribute], or set an explicit Type on '{0}', for example [CedarAttribute(Type = CedarType.String)].",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A class or struct of the project without a [CedarAttribute] property would silently become an empty record. Mark its properties, set the Type property of [CedarAttribute], or put [CedarRecord] on the type when an empty record is intended.",
        helpLinkUri: HelpLinkBase + "cedar007");

    public static readonly DiagnosticDescriptor InvalidAction = new DiagnosticDescriptor(
        id: "CEDAR008",
        title: "Action declaration is not valid",
        messageFormat: "Action '{0}': {1}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "An action is a const string field, or an enum member, of a type marked [CedarActions], and the field carries [CedarAction]. The name must not be empty, Principal, Principals, Resource and Resources must name [CedarEntity] or [CedarExternal] types of this project, Context must be a [CedarRecord] type of this project, and Principal and Principals (or Resource and Resources) cannot both be set on one attribute.",
        helpLinkUri: HelpLinkBase + "cedar008");

    public static readonly DiagnosticDescriptor UnsupportedPolicy = new DiagnosticDescriptor(
        id: "CEDAR009",
        title: "Policy declaration or expression is not supported",
        messageFormat: "Policy '{0}': {1}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A raw policy is a const string field that holds the Cedar text. A typed policy is a static property or method that returns Policy, built with Policy.Permit or Policy.Forbid and When or Unless conditions. A condition uses only comparisons, &&, ||, !, attribute paths, Contains, Has and Entity<T>. Write anything else as raw Cedar text.",
        helpLinkUri: HelpLinkBase + "cedar009");

    public static readonly DiagnosticDescriptor PolicyAttributeUnavailable = new DiagnosticDescriptor(
        id: "CEDAR010",
        title: "Policy attribute is not available",
        messageFormat: "Policy '{0}': attribute '{1}' is not available on '{2}': {3}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A typed policy can read only properties that carry [CedarAttribute] and are declared on the type that the expression reads them from or on one of its base classes, also a base class of a referenced assembly. A property of a type of another assembly and the context of an action that is not named in the scope are not available.",
        helpLinkUri: HelpLinkBase + "cedar010");

    public static readonly DiagnosticDescriptor PolicyTypeInvalid = new DiagnosticDescriptor(
        id: "CEDAR011",
        title: "Policy type is not a Cedar entity or stub",
        messageFormat: "Policy '{0}': '{1}' is not a [CedarEntity] or [CedarExternal] type of this project",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "The type argument of Entity<T>, Is<T>, IsIn<T, TParent>, In and Equals<T> in a typed policy must be a [CedarEntity] or [CedarExternal] type of this project.",
        helpLinkUri: HelpLinkBase + "cedar011");

    public static readonly DiagnosticDescriptor ActionNotDeclared = new DiagnosticDescriptor(
        id: "CEDAR012",
        title: "Action is not declared",
        messageFormat: "Policy '{0}': '{1}' is not an action. Reference a field marked [CedarAction] in a type marked [CedarActions].",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A typed policy names its action with a const string field or an enum member that carries [CedarAction] and is declared in a type marked [CedarActions] of this project. A string literal or any other value is not an action.",
        helpLinkUri: HelpLinkBase + "cedar012");
    public static readonly DiagnosticDescriptor BaseClassUnreadable = new DiagnosticDescriptor(
        id: "CEDAR013",
        title: "Base class cannot be read",
        messageFormat: "Type '{0}' derives from '{1}', which cannot be read: {2}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "An entity or record includes the [CedarAttribute] properties of its base classes, also those of a referenced assembly. A generic base class that has such properties, a base class that does not resolve, and a property of a base class of another assembly whose type is a record, entity or stub of another assembly cannot be read, so the generator would emit an incomplete shape. Share only scalars, collections of them and enums from a library, or declare the shared properties in a base class of this project.",
        helpLinkUri: HelpLinkBase + "cedar013");

    public static readonly DiagnosticDescriptor InvalidGeneratedNamespace = new DiagnosticDescriptor(
        id: "CEDAR014",
        title: "Generated namespace is not valid",
        messageFormat: "The value '{0}' of the MSBuild property CedarGeneratedNamespace is not a valid C# namespace",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "CedarGeneratedNamespace sets the C# namespace of the generated classes CedarFragment, CedarActionNames and CedarTypeNames. It must be dot-separated identifiers, for example Billing.Cedar.Generated: no empty segment, no character that an identifier cannot contain, no segment that starts with a digit and no C# keyword as a segment. Remove the property to use the default, <AssemblyName>.Cedar.Generated.",
        helpLinkUri: HelpLinkBase + "cedar014");
}

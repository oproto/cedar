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
        description: "Entity, record and external types share one name space per project, and the attributes of one type must have distinct names.",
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
}

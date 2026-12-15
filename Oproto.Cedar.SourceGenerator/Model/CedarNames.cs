namespace Oproto.Cedar.SourceGenerator.Model;

/// <summary>
/// The names of the Oproto.Cedar types that the generator matches by name (it has no reference to Oproto.Cedar) and the
/// names of the code it generates. A rename of one of these types touches this file and the type in Oproto.Cedar.
/// </summary>
internal static class CedarNames
{
    /// <summary>The namespace of every Oproto.Cedar type.</summary>
    public const string LibraryNamespace = "Oproto.Cedar";

    // ---- attributes of the third slice (the earlier ones are constants of TypeMapper) ---------------------------
    public const string ActionsAttribute = "CedarActionsAttribute";
    public const string ActionAttribute = "CedarActionAttribute";
    public const string PolicyAttribute = "CedarPolicyAttribute";

    /// <summary>The metadata name that <c>ForAttributeWithMetadataName</c> takes.</summary>
    public const string ActionsAttributeMetadataName = LibraryNamespace + "." + ActionsAttribute;

    /// <summary>The metadata name that <c>ForAttributeWithMetadataName</c> takes.</summary>
    public const string PolicyAttributeMetadataName = LibraryNamespace + "." + PolicyAttribute;

    // ---- named arguments of the action attributes ---------------------------------------------------------------
    public const string PrincipalArgument = "Principal";
    public const string ResourceArgument = "Resource";
    public const string PrincipalsArgument = "Principals";
    public const string ResourcesArgument = "Resources";
    public const string ContextArgument = "Context";

    // ---- named arguments of [CedarPolicy] -----------------------------------------------------------------------
    public const string PolicyNameArgument = "Name";
    public const string PolicyDescriptionArgument = "Description";

    // ---- policy builder types (used by the policy translator) ---------------------------------------------------
    public const string PolicyType = "Policy";
    public const string EntityScopeType = "EntityScope";
    public const string ActionScopeType = "ActionScope";
    public const string ScopeClauseType = "ScopeClause";
    public const string ActionClauseType = "ActionClause";
    public const string EntityRefType = "EntityRef";

    // ---- policy builder members ---------------------------------------------------------------------------------
    public const string PermitMethod = "Permit";
    public const string ForbidMethod = "Forbid";
    public const string EntityMethod = "Entity";
    public const string HasMethod = "Has";
    public const string WhenMethod = "When";
    public const string UnlessMethod = "Unless";
    public const string AnyMethod = "Any";
    public const string IsMethod = "Is";
    public const string InMethod = "In";
    public const string IsInMethod = "IsIn";
    public const string EqualsMethod = "Equals";
    public const string ContainsMethod = "Contains";

    // ---- parameter names of the policy builder (named arguments are matched by these) ---------------------------
    public const string PrincipalParameter = "principal";
    public const string ActionParameter = "action";
    public const string ResourceParameter = "resource";
    public const string ConditionParameter = "condition";

    // ---- the variables of a Cedar policy ------------------------------------------------------------------------
    public const string PrincipalVariable = "principal";
    public const string ActionVariable = "action";
    public const string ResourceVariable = "resource";
    public const string ContextVariable = "context";

    // ---- generated code -----------------------------------------------------------------------------------------
    // The namespace of the generated classes is per assembly, see GeneratedNamespaceRules.
    public const string ActionNamesClass = "CedarActionNames";
    public const string ActionNamesFile = "CedarActionNames.g.cs";
    // The constants of the qualified type names. One place to rename them.
    public const string TypeNamesClass = "CedarTypeNames";
    public const string TypeNamesFile = "CedarTypeNames.g.cs";
    public const string EntitiesClass = "Entities";
    public const string CommonTypesClass = "CommonTypes";
    public const string ActionTypeConstant = "ActionType";
    public const string PoliciesJsonConstant = "PoliciesJson";

    /// <summary>The Cedar prefix of an action UID: <c>Billing::Action::"read"</c>.</summary>
    public const string ActionEntityType = "Action";

    /// <summary>
    /// The words that an attribute name cannot be written after a dot with, so it is written as <c>["name"]</c>.
    /// </summary>
    public static readonly string[] ReservedWords = { "true", "false", "if", "then", "else", "in", "is", "like", "has" };
}

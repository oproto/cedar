namespace Oproto.Cedar.Merge;

/// <summary>The codes of <see cref="MergeDiagnostic.Code"/>.</summary>
public static class MergeCodes
{
    /// <summary>A fragment file is not valid JSON.</summary>
    public const string InvalidJson = "CEDARM001";

    /// <summary>A source has a schema file but no externals file.</summary>
    public const string MissingExternals = "CEDARM002";

    /// <summary>A source has an externals or policies file but no schema file.</summary>
    public const string MissingSchema = "CEDARM003";

    /// <summary>The <c>formatVersion</c> of an externals or policies file is missing or not the integer 1.</summary>
    public const string UnsupportedFormatVersion = "CEDARM004";

    /// <summary>A fragment file does not have the expected layout.</summary>
    public const string InvalidLayout = "CEDARM005";

    /// <summary>Two sources define the same schema item differently.</summary>
    public const string SchemaConflict = "CEDARM010";

    /// <summary>Two sources define the same policy name differently.</summary>
    public const string PolicyConflict = "CEDARM011";

    /// <summary>A stub names a type that no source defines.</summary>
    public const string UnresolvedStub = "CEDARM020";

    /// <summary>An attribute of a stub differs from the definition of the owner.</summary>
    public const string StubAttributeMismatch = "CEDARM021";

    /// <summary>A reference in the merged schema names a type that no source defines.</summary>
    public const string UnresolvedReference = "CEDARM022";

    /// <summary>A namespace is empty (target profile).</summary>
    public const string EmptyNamespace = "CEDARM030";

    /// <summary>The merged schema is above the size limit (target profile).</summary>
    public const string SchemaTooLarge = "CEDARM031";

    /// <summary>The merged schema has more namespaces than the limit (target profile).</summary>
    public const string TooManyNamespaces = "CEDARM032";

    /// <summary>A policy statement is above the size limit (target profile).</summary>
    public const string PolicyTooLarge = "CEDARM033";

    /// <summary>There are more policy templates than the limit (target profile).</summary>
    public const string TooManyTemplates = "CEDARM034";

    /// <summary>A policy name has a character that the target does not accept, or is longer than the limit (target profile).</summary>
    public const string InvalidPolicyName = "CEDARM035";
    /// <summary>The Cedar CLI rejected the merged schema or policies.</summary>
    public const string CedarValidation = "CEDARM040";

    /// <summary>The <c>assembly</c> member of a file differs from the assembly name of its source.</summary>
    public const string AssemblyMismatch = "CEDARM101";
    /// <summary>The merged schema is at or above the warning percentage of the size limit, and not above the limit (warning, target profile).</summary>
    public const string SchemaSizeWarning = "CEDARM102";
}

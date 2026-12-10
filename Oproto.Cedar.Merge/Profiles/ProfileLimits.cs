namespace Oproto.Cedar.Merge;

/// <summary>The size and count limits of the Verified Permissions profile. A value equal to the limit passes.</summary>
public sealed record ProfileLimits
{
    /// <summary>The default limits.</summary>
    public static ProfileLimits Default { get; } = new ProfileLimits();

    /// <summary>The largest merged schema in bytes, written without whitespace.</summary>
    public int MaxSchemaBytes { get; init; } = 100000;

    /// <summary>The largest number of namespaces.</summary>
    public int MaxNamespaces { get; init; } = 100;

    /// <summary>The largest policy statement in UTF-8 bytes.</summary>
    public int MaxPolicyBytes { get; init; } = 10000;

    /// <summary>The largest number of policy templates.</summary>
    public int MaxTemplates { get; init; } = 40;
    /// <summary>
    /// The longest policy name in characters. The service allows 150 characters and the name is sent as
    /// <c>name/&lt;name&gt;</c>, so the default is 150 minus the 5 characters of the prefix.
    /// </summary>
    public int MaxPolicyNameLength { get; init; } = 145;
    /// <summary>
    /// The percentage of <see cref="MaxSchemaBytes"/> from which the profile warns (<c>CEDARM102</c>) that the merged
    /// schema nears the limit. 0 disables the warning. A value of 100 or more never warns, because the error <c>CEDARM031</c> takes over above the limit.
    /// </summary>
    public int SchemaSizeWarningPercent { get; init; } = 80;
}

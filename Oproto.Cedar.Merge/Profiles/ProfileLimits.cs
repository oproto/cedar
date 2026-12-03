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
}

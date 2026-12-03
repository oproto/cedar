namespace Oproto.Cedar.Merge;

/// <summary>A namespace of the merged schema.</summary>
/// <param name="Name">The schema key, possibly empty.</param>
/// <param name="Sources">The names of the sources that define items in it, in ordinal order.</param>
public sealed record ProfileNamespace(string Name, IReadOnlyList<string> Sources);

/// <summary>A merged policy.</summary>
/// <param name="Name">The policy name.</param>
/// <param name="Kind">Either <c>static</c> or <c>template</c>.</param>
/// <param name="StatementByteCount">The size of the statement in UTF-8 bytes.</param>
/// <param name="Sources">The names of the sources that declare the policy, in ordinal order.</param>
public sealed record ProfilePolicy(string Name, string Kind, int StatementByteCount, IReadOnlyList<string> Sources);

/// <summary>The <c>namespace</c> member of an externals file or a policy manifest.</summary>
/// <param name="Source">The name of the source.</param>
/// <param name="File">Either <c>externals</c> or <c>policies</c>.</param>
/// <param name="Namespace">The value of the member, possibly empty.</param>
public sealed record ProfileSourceNamespace(string Source, string File, string Namespace);

/// <summary>The facts about a merged result that an <see cref="ITargetProfile"/> checks.</summary>
public sealed class ProfileInput
{
    /// <summary>Creates the input.</summary>
    /// <param name="namespaces">The namespaces of the merged schema.</param>
    /// <param name="compactSchemaByteCount">The UTF-8 size of the merged schema written without whitespace.</param>
    /// <param name="policies">The merged policies.</param>
    /// <param name="sourceNamespaces">The namespace members of the externals files and policy manifests.</param>
    public ProfileInput(
        IReadOnlyList<ProfileNamespace> namespaces,
        int compactSchemaByteCount,
        IReadOnlyList<ProfilePolicy> policies,
        IReadOnlyList<ProfileSourceNamespace> sourceNamespaces)
    {
        Namespaces = namespaces ?? throw new ArgumentNullException(nameof(namespaces));
        CompactSchemaByteCount = compactSchemaByteCount;
        Policies = policies ?? throw new ArgumentNullException(nameof(policies));
        SourceNamespaces = sourceNamespaces ?? throw new ArgumentNullException(nameof(sourceNamespaces));
    }

    /// <summary>The namespaces of the merged schema, in ordinal order.</summary>
    public IReadOnlyList<ProfileNamespace> Namespaces { get; }

    /// <summary>The UTF-8 size of the merged schema written without whitespace, with sorted keys.</summary>
    public int CompactSchemaByteCount { get; }

    /// <summary>The merged policies, sorted by name.</summary>
    public IReadOnlyList<ProfilePolicy> Policies { get; }

    /// <summary>The namespace members of the externals files and policy manifests, in source order.</summary>
    public IReadOnlyList<ProfileSourceNamespace> SourceNamespaces { get; }
}

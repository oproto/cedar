namespace Oproto.Cedar.Merge;

/// <summary>The outcome of <see cref="FragmentFolder.Discover"/>.</summary>
public sealed class FragmentDiscovery
{
    internal FragmentDiscovery(IReadOnlyList<FragmentSource> sources, IReadOnlyList<MergeDiagnostic> diagnostics)
    {
        Sources = sources;
        Diagnostics = diagnostics;
    }

    /// <summary>The complete sources, in ordinal order of their names.</summary>
    public IReadOnlyList<FragmentSource> Sources { get; }

    /// <summary>Problems with the file layout, for example a schema file without an externals file. These are errors.</summary>
    public IReadOnlyList<MergeDiagnostic> Diagnostics { get; }
}

namespace Oproto.Cedar.Merge.Internal;

/// <summary>Helpers to build diagnostics and JSON Pointers.</summary>
internal static class Diag
{
    public static MergeDiagnostic Error(string code, string message, IReadOnlyList<string> sources, string? path) =>
        new MergeDiagnostic(code, MergeSeverity.Error, message, sources, path);

    public static MergeDiagnostic Warning(string code, string message, IReadOnlyList<string> sources, string? path) =>
        new MergeDiagnostic(code, MergeSeverity.Warning, message, sources, path);

    /// <summary>Escapes one JSON Pointer segment (RFC 6901).</summary>
    public static string Escape(string segment) =>
        segment.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);

    /// <summary>Builds a pointer from unescaped segments.</summary>
    public static string Pointer(params string[] segments)
    {
        var builder = new System.Text.StringBuilder();
        foreach (var segment in segments)
        {
            builder.Append('/').Append(Escape(segment));
        }

        return builder.ToString();
    }

    public static string QualifiedName(string ns, string local) => ns.Length == 0 ? local : ns + "::" + local;
}

/// <summary>The fixed order of diagnostics: code, path, sources, message, all ordinal.</summary>
internal sealed class DiagnosticOrder : IComparer<MergeDiagnostic>
{
    public static DiagnosticOrder Instance { get; } = new DiagnosticOrder();

    public int Compare(MergeDiagnostic? x, MergeDiagnostic? y)
    {
        if (ReferenceEquals(x, y))
        {
            return 0;
        }

        if (x is null)
        {
            return -1;
        }

        if (y is null)
        {
            return 1;
        }

        var result = string.CompareOrdinal(x.Code, y.Code);
        if (result != 0)
        {
            return result;
        }

        result = string.CompareOrdinal(x.Path ?? string.Empty, y.Path ?? string.Empty);
        if (result != 0)
        {
            return result;
        }

        result = string.CompareOrdinal(string.Join("\n", x.Sources), string.Join("\n", y.Sources));
        if (result != 0)
        {
            return result;
        }

        return string.CompareOrdinal(x.Message, y.Message);
    }
}

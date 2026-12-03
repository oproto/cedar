using Oproto.Cedar.Merge.Internal;

namespace Oproto.Cedar.Merge;

/// <summary>Finds the fragment files of a folder and reads them into <see cref="FragmentSource"/> objects. This is the only place of the library that reads files.</summary>
public static class FragmentFolder
{
    private const string SchemaSuffix = ".cedarschema.json";
    private const string ExternalsSuffix = ".cedarexternals.json";
    private const string PoliciesSuffix = ".cedarpolicies.json";

    /// <summary>
    /// Searches a folder recursively. The files of one directory with one stem form a source:
    /// <c>&lt;stem&gt;.cedarschema.json</c>, <c>&lt;stem&gt;.cedarexternals.json</c> and optionally
    /// <c>&lt;stem&gt;.cedarpolicies.json</c>. Other files are ignored. The name of a source is its directory relative to
    /// <paramref name="root"/> with <c>/</c> separators, or the stem for files directly in <paramref name="root"/>.
    /// </summary>
    /// <param name="root">The folder to search.</param>
    /// <param name="exclude">Globs matched against the path of each file relative to <paramref name="root"/>, with <c>/</c> separators. <c>*</c> and <c>?</c> stay inside a segment, <c>**</c> spans segments. Null for none.</param>
    /// <param name="nameOverride">A name that replaces the computed name of every source found, or null.</param>
    /// <returns>The sources and the layout problems.</returns>
    /// <exception cref="DirectoryNotFoundException"><paramref name="root"/> does not exist.</exception>
    /// <exception cref="IOException">A file cannot be read.</exception>
    public static FragmentDiscovery Discover(string root, IReadOnlyList<string>? exclude, string? nameOverride = null)
    {
        ArgumentNullException.ThrowIfNull(root);
        var rootPath = Path.GetFullPath(root);
        if (!Directory.Exists(rootPath))
        {
            throw new DirectoryNotFoundException($"The folder '{root}' does not exist.");
        }

        // Key: relative directory plus stem. Value: the relative file paths by kind.
        var groups = new SortedDictionary<string, Group>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(rootPath, "*.json", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(rootPath, file).Replace('\\', '/');
            var fileName = Path.GetFileName(file);
            var kind = KindOf(fileName, out var stem);
            if (kind == FileKind.None || IsExcluded(relative, exclude))
            {
                continue;
            }

            var slash = relative.LastIndexOf('/');
            var directory = slash < 0 ? string.Empty : relative.Substring(0, slash);
            var key = directory + "\n" + stem;
            if (!groups.TryGetValue(key, out var group))
            {
                group = new Group(directory, stem);
                groups[key] = group;
            }

            group.Set(kind, relative, file);
        }

        var sources = new List<FragmentSource>();
        var diagnostics = new List<MergeDiagnostic>();
        foreach (var group in groups.Values)
        {
            var name = nameOverride ?? (group.Directory.Length == 0 ? group.Stem : group.Directory);
            if (group.SchemaPath == null)
            {
                var present = string.Join(", ", new[] { group.ExternalsRelative, group.PoliciesRelative }.Where(p => p != null));
                diagnostics.Add(Diag.Error(
                    MergeCodes.MissingSchema,
                    $"Found {present} but no {group.Stem}{SchemaSuffix} next to it (source '{name}').",
                    new[] { name },
                    null));
                continue;
            }

            if (group.ExternalsPath == null)
            {
                diagnostics.Add(Diag.Error(
                    MergeCodes.MissingExternals,
                    $"Found {group.SchemaRelative} but no {group.Stem}{ExternalsSuffix} next to it (source '{name}').",
                    new[] { name },
                    null));
                continue;
            }

            sources.Add(new FragmentSource(
                name,
                File.ReadAllText(group.SchemaPath),
                File.ReadAllText(group.ExternalsPath),
                group.PoliciesPath == null ? null : File.ReadAllText(group.PoliciesPath),
                group.Stem)
            {
                SchemaFile = group.SchemaRelative,
                ExternalsFile = group.ExternalsRelative,
                PoliciesFile = group.PoliciesRelative,
            });
        }

        sources.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        diagnostics.Sort(DiagnosticOrder.Instance);
        return new FragmentDiscovery(sources, diagnostics);
    }

    private static bool IsExcluded(string relative, IReadOnlyList<string>? exclude)
    {
        if (exclude == null)
        {
            return false;
        }

        foreach (var pattern in exclude)
        {
            if (GlobMatcher.IsMatch(pattern, relative))
            {
                return true;
            }
        }

        return false;
    }

    private static FileKind KindOf(string fileName, out string stem)
    {
        stem = string.Empty;
        if (TryStem(fileName, SchemaSuffix, out stem))
        {
            return FileKind.Schema;
        }

        if (TryStem(fileName, ExternalsSuffix, out stem))
        {
            return FileKind.Externals;
        }

        if (TryStem(fileName, PoliciesSuffix, out stem))
        {
            return FileKind.Policies;
        }

        return FileKind.None;
    }

    private static bool TryStem(string fileName, string suffix, out string stem)
    {
        if (fileName.Length > suffix.Length && fileName.EndsWith(suffix, StringComparison.Ordinal))
        {
            stem = fileName.Substring(0, fileName.Length - suffix.Length);
            return true;
        }

        stem = string.Empty;
        return false;
    }

    private enum FileKind
    {
        None,
        Schema,
        Externals,
        Policies,
    }

    private sealed class Group
    {
        public Group(string directory, string stem)
        {
            Directory = directory;
            Stem = stem;
        }

        public string Directory { get; }

        public string Stem { get; }

        public string? SchemaPath { get; private set; }

        public string? ExternalsPath { get; private set; }

        public string? PoliciesPath { get; private set; }

        public string? SchemaRelative { get; private set; }

        public string? ExternalsRelative { get; private set; }

        public string? PoliciesRelative { get; private set; }

        public void Set(FileKind kind, string relative, string full)
        {
            switch (kind)
            {
                case FileKind.Schema:
                    SchemaPath = full;
                    SchemaRelative = relative;
                    break;
                case FileKind.Externals:
                    ExternalsPath = full;
                    ExternalsRelative = relative;
                    break;
                default:
                    PoliciesPath = full;
                    PoliciesRelative = relative;
                    break;
            }
        }
    }
}

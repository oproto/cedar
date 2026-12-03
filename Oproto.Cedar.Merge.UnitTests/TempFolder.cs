namespace Oproto.Cedar.Merge.UnitTests;

/// <summary>A temporary directory that is deleted on dispose.</summary>
internal sealed class TempFolder : IDisposable
{
    public TempFolder()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cedar-merge-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    /// <summary>Writes a file at a relative path with "/" separators and returns its full path.</summary>
    public string Write(string relative, string content = "{}")
    {
        var full = System.IO.Path.Combine(Path, relative.Replace('/', System.IO.Path.DirectorySeparatorChar));
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content);
        return full;
    }

    /// <summary>Writes the schema and externals files of a stem in a directory (empty for the root).</summary>
    public void WriteSource(string directory, string stem, bool policies = false)
    {
        var prefix = directory.Length == 0 ? string.Empty : directory + "/";
        Write(prefix + stem + ".cedarschema.json", Frag.Schema(Frag.Ns(stem)));
        Write(prefix + stem + ".cedarexternals.json", Frag.Externals(stem, stem));
        if (policies)
        {
            Write(prefix + stem + ".cedarpolicies.json", Frag.Policies(stem, stem));
        }
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}

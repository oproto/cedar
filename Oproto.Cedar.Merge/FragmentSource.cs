namespace Oproto.Cedar.Merge;

/// <summary>
/// The files that one project writes to <c>bin/cedar</c>, as text: the schema, the externals file and, when the
/// project has policies, the policy manifest. The merge reads these objects and never touches the file system.
/// </summary>
public sealed class FragmentSource
{
    /// <summary>Creates a source.</summary>
    /// <param name="name">The name of the source, unique in a merge. It is used in diagnostics and sorts the sources.</param>
    /// <param name="schemaJson">The text of the <c>.cedarschema.json</c> file.</param>
    /// <param name="externalsJson">The text of the <c>.cedarexternals.json</c> file.</param>
    /// <param name="policiesJson">The text of the <c>.cedarpolicies.json</c> file, or null when the project has no policies.</param>
    /// <param name="assemblyName">The assembly name that the files are named after, or null when unknown.</param>
    public FragmentSource(string name, string schemaJson, string externalsJson, string? policiesJson = null, string? assemblyName = null)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
        SchemaJson = schemaJson ?? throw new ArgumentNullException(nameof(schemaJson));
        ExternalsJson = externalsJson ?? throw new ArgumentNullException(nameof(externalsJson));
        PoliciesJson = policiesJson;
        AssemblyName = assemblyName;
    }

    /// <summary>The name of the source.</summary>
    public string Name { get; }

    /// <summary>The assembly name (the file stem). The merge compares it with the <c>assembly</c> member of the files when it is set.</summary>
    public string? AssemblyName { get; }

    /// <summary>The text of the schema file.</summary>
    public string SchemaJson { get; }

    /// <summary>The text of the externals file.</summary>
    public string ExternalsJson { get; }

    /// <summary>The text of the policy manifest, or null.</summary>
    public string? PoliciesJson { get; }

    /// <summary>A path to show for the schema file in the report. It is not read.</summary>
    public string? SchemaFile { get; init; }

    /// <summary>A path to show for the externals file in the report. It is not read.</summary>
    public string? ExternalsFile { get; init; }

    /// <summary>A path to show for the policy manifest in the report. It is not read.</summary>
    public string? PoliciesFile { get; init; }
}

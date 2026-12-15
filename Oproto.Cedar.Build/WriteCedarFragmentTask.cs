using System.Text;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using MSBuildTask = Microsoft.Build.Utilities.Task;
namespace Oproto.Cedar.Build;
/// <summary>
/// Writes <c>&lt;AssemblyName&gt;.cedarschema.json</c>, <c>&lt;AssemblyName&gt;.cedarexternals.json</c> and,
/// when the project has policies, <c>&lt;AssemblyName&gt;.cedarpolicies.json</c> from the constants of the generated <c>CedarFragment</c> class of the compiled assembly (found by name, in any namespace).
/// </summary>
/// <remarks>
/// The type is public because MSBuild can only load public task classes. The task ships inside the
/// <c>Oproto.Cedar</c> package under <c>build/</c> and is run by <c>Oproto.Cedar.targets</c>.
/// </remarks>
public sealed class WriteCedarFragmentTask : MSBuildTask
{
    internal const string SchemaSuffix = ".cedarschema.json";
    internal const string ExternalsSuffix = ".cedarexternals.json";
    internal const string PoliciesSuffix = ".cedarpolicies.json";
    /// <summary>The compiled assembly that the source generator ran for, normally the intermediate assembly in obj.</summary>
    [Required]
    public string AssemblyPath { get; set; } = string.Empty;
    /// <summary>The assembly name, which is the base name of the files.</summary>
    [Required]
    public string AssemblyName { get; set; } = string.Empty;
    /// <summary>The directory that receives the files. It is created when it is missing.</summary>
    [Required]
    public string OutputDirectory { get; set; } = string.Empty;
    /// <summary>The files that were written. Empty when the assembly has no Cedar types.</summary>
    [Output]
    public ITaskItem[] WrittenFiles { get; set; } = Array.Empty<ITaskItem>();
    /// <inheritdoc />
    public override bool Execute()
    {
        WrittenFiles = Array.Empty<ITaskItem>();
        var schemaPath = Path.Combine(OutputDirectory, AssemblyName + SchemaSuffix);
        var externalsPath = Path.Combine(OutputDirectory, AssemblyName + ExternalsSuffix);
        var policiesPath = Path.Combine(OutputDirectory, AssemblyName + PoliciesSuffix);
        // Never leave the files of an earlier build behind, whatever happens next.
        if (!TryDelete(schemaPath) || !TryDelete(externalsPath) || !TryDelete(policiesPath))
        {
            return false;
        }
        if (!File.Exists(AssemblyPath))
        {
            Log.LogError("Oproto.Cedar: the compiled assembly '{0}' does not exist.", AssemblyPath);
            return false;
        }
        CedarFragmentReadResult result;
        try
        {
            result = CedarFragmentReader.Read(AssemblyPath);
        }
        catch (Exception e) when (e is BadImageFormatException or IOException or UnauthorizedAccessException)
        {
            Log.LogError("Oproto.Cedar: cannot read the compiled assembly '{0}': {1}", AssemblyPath, e.Message);
            return false;
        }
        if (result.Fragments.Count > 1)
        {
            Log.LogError(
                "Oproto.Cedar: the assembly '{0}' has more than one CedarFragment class, in the namespaces {1}. " +
                "The source generator emits one, so another source declares a class with that name and one of its constants. Remove or rename it.",
                AssemblyName,
                string.Join(", ", result.Fragments.Select(fragment => "'" + fragment.GeneratedNamespace + "'")));
            return false;
        }

        if (result.Fragment is null)
        {
            if (result.HasCedarTypes)
            {
                Log.LogError(
                    "Oproto.Cedar: the assembly '{0}' declares Cedar types but the source generator produced no CedarFragment. " +
                    "Fix the CEDAR diagnostics of the build. A CEDAR diagnostic with its severity lowered to none or warning in a .globalconfig file or in NoWarn also causes this.",
                    AssemblyName);
                return false;
            }
            Log.LogMessage(MessageImportance.Low, "Oproto.Cedar: the assembly '{0}' declares no Cedar types, so no fragment files are written.", AssemblyName);
            return true;
        }
        if (string.IsNullOrEmpty(result.Fragment.SchemaJson))
        {
            Log.LogError("Oproto.Cedar: CedarFragment.SchemaJson of '{0}' is missing or empty.", AssemblyName);
        }
        if (string.IsNullOrEmpty(result.Fragment.ExternalsJson))
        {
            Log.LogError("Oproto.Cedar: CedarFragment.ExternalsJson of '{0}' is missing or empty.", AssemblyName);
        }
        if (result.Fragment.PoliciesJson is { Length: 0 })
        {
            Log.LogError("Oproto.Cedar: CedarFragment.PoliciesJson of '{0}' is empty.", AssemblyName);
        }
        if (Log.HasLoggedErrors)
        {
            return false;
        }
        try
        {
            Directory.CreateDirectory(OutputDirectory);
            var encoding = new UTF8Encoding(false);
            File.WriteAllText(schemaPath, result.Fragment.SchemaJson + "\n", encoding);
            File.WriteAllText(externalsPath, result.Fragment.ExternalsJson + "\n", encoding);
            if (result.Fragment.PoliciesJson is not null)
            {
                File.WriteAllText(policiesPath, result.Fragment.PoliciesJson + "\n", encoding);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.LogError("Oproto.Cedar: cannot write to '{0}': {1}", OutputDirectory, e.Message);
            return false;
        }
        Log.LogMessage(MessageImportance.Normal, "Oproto.Cedar: wrote {0}", schemaPath);
        Log.LogMessage(MessageImportance.Normal, "Oproto.Cedar: wrote {0}", externalsPath);
        var written = new List<ITaskItem> { new TaskItem(schemaPath), new TaskItem(externalsPath) };
        if (result.Fragment.PoliciesJson is not null)
        {
            Log.LogMessage(MessageImportance.Normal, "Oproto.Cedar: wrote {0}", policiesPath);
            written.Add(new TaskItem(policiesPath));
        }
        WrittenFiles = written.ToArray();
        return !Log.HasLoggedErrors;
    }
    private bool TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.LogError("Oproto.Cedar: cannot delete the old file '{0}': {1}", path, e.Message);
            return false;
        }
    }
}

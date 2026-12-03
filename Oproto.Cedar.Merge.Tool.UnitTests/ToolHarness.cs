using System.Text.Json;
using Oproto.Cedar.Merge.Tool;

namespace Oproto.Cedar.Merge.Tool.UnitTests;

/// <summary>The outcome of one run of the tool.</summary>
internal sealed record RunResult(int ExitCode, string Output, string Error);

/// <summary>A temporary directory that is deleted on dispose, with helpers to write fragment files.</summary>
internal sealed class TempFolder : IDisposable
{
    public TempFolder()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cedar-merge-tool-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string Combine(string relative) => System.IO.Path.Combine(Path, relative.Replace('/', System.IO.Path.DirectorySeparatorChar));

    public string Write(string relative, string content)
    {
        var full = Combine(relative);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content);
        return full;
    }

    /// <summary>Writes a source with one entity type in a namespace named like the stem. Returns the directory.</summary>
    public string WriteSource(string directory, string stem, string? entities = null, string? externals = null, string? policies = null, string? assembly = null)
    {
        var prefix = directory.Length == 0 ? string.Empty : directory + "/";
        Write(prefix + stem + ".cedarschema.json", Fragments.Schema(stem, entities ?? Fragments.Entity("Thing")));
        Write(prefix + stem + ".cedarexternals.json", externals ?? Fragments.Externals(stem, assembly ?? stem));
        if (policies != null)
        {
            Write(prefix + stem + ".cedarpolicies.json", policies);
        }

        return Combine(directory);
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

internal static class Fragments
{
    public static string Entity(string name) => "\"" + name + "\":{\"shape\":{\"type\":\"Record\",\"attributes\":{\"Id\":{\"type\":\"String\"}}}}";

    public static string Schema(string ns, string entities) => "{\"" + ns + "\":{\"entityTypes\":{" + entities + "},\"actions\":{}}}";

    public static string Externals(string ns, string assembly, string stubs = "") =>
        "{\"formatVersion\":1,\"assembly\":\"" + assembly + "\",\"namespace\":\"" + ns + "\",\"externalTypes\":[" + stubs + "]}";

    public static string Policies(string ns, string assembly, string policies) =>
        "{\"formatVersion\":1,\"assembly\":\"" + assembly + "\",\"namespace\":\"" + ns + "\",\"policies\":[" + policies + "]}";

    public static string Policy(string name, string statement = "permit (principal, action, resource);") =>
        "{\"name\":\"" + name + "\",\"kind\":\"static\",\"statement\":\"" + statement + "\"}";
}

internal static class Tool
{
    public static RunResult Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var exit = Program.Run(args, output, error);
        return new RunResult(exit, output.ToString(), error.ToString());
    }

    public static JsonDocument ReadReport(string reportPath) => JsonDocument.Parse(File.ReadAllText(reportPath));
}

/// <summary>A fact that is skipped when the Cedar CLI is not on PATH.</summary>
public sealed class CedarCliFactAttribute : FactAttribute
{
    public CedarCliFactAttribute()
    {
        if (!OnPath("cedar"))
        {
            Skip = "The Cedar CLI ('cedar') is not on PATH. Install it with 'cargo install cedar-policy-cli --locked' to run this test.";
        }
    }

    private static bool OnPath(string name)
    {
        var fileName = OperatingSystem.IsWindows() ? name + ".exe" : name;
        foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                if (File.Exists(Path.Combine(directory, fileName)))
                {
                    return true;
                }
            }
            catch (ArgumentException)
            {
            }
        }

        return false;
    }
}

/// <summary>A fact that is skipped on Windows, for tests that use a shell script as a fake binary.</summary>
public sealed class UnixFactAttribute : FactAttribute
{
    public UnixFactAttribute()
    {
        if (OperatingSystem.IsWindows())
        {
            Skip = "The test uses a shell script as a fake Cedar CLI and runs only on Unix.";
        }
    }
}

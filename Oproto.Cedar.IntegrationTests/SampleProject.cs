using System.Diagnostics;
using System.Reflection;
using System.Text;
namespace Oproto.Cedar.IntegrationTests;
/// <summary>The result of one <c>dotnet build</c> of a sample project.</summary>
internal sealed record BuildResult(int ExitCode, string Output);
/// <summary>
/// A throwaway project that references the packed <c>Oproto.Cedar</c> package. It restores offline from the
/// package directory of this repository into its own packages folder, so the global NuGet cache never serves
/// a stale <c>0.0.0-dev</c>.
/// </summary>
internal sealed class SampleProject : IDisposable
{
    private static readonly TimeSpan BuildTimeout = TimeSpan.FromMinutes(3);
    /// <param name="targetFramework">The target framework property line.</param>
    /// <param name="assemblyName">The assembly name. The default is the project name, Sample.</param>
    /// <param name="extraItems">Further MSBuild items, for example a reference to the assembly of another sample project.</param>
    /// <param name="extraProperties">Further MSBuild properties, for example <c>OutputType</c> or <c>CedarGeneratedNamespace</c>.</param>
    public SampleProject(
        string? targetFramework = "<TargetFramework>net10.0</TargetFramework>",
        string? assemblyName = null,
        string extraItems = "",
        string extraProperties = "")
    {
        Directory = Path.Combine(Path.GetTempPath(), "cedar-sample-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(Directory);
        var packageDirectory = PackageDirectory;
        // A sample for net8.0 needs the targeting pack of the newest .NET 8 patch that the SDK knows. An SDK 10 does not ship it,
        // and the .NET 8 runtime that CI installs is not always that patch, so NuGet downloads it. nuget.org is then a source for
        // the packs of the framework only. Oproto.Cedar comes from the local directory in every case.
        var needsTargetingPack = targetFramework?.Contains("net8.0", StringComparison.Ordinal) == true;
        File.WriteAllText(Path.Combine(Directory, "NuGet.config"), $"""
            <?xml version="1.0" encoding="utf-8"?>
            <configuration>
              <packageSources>
                <clear />
                <add key="local" value="{packageDirectory}" />
                {(needsTargetingPack ? "<add key=\"nuget.org\" value=\"https://api.nuget.org/v3/index.json\" />" : string.Empty)}
              </packageSources>
              {(needsTargetingPack ? """
              <packageSourceMapping>
                <packageSource key="local">
                  <package pattern="Oproto.Cedar" />
                </packageSource>
                <packageSource key="nuget.org">
                  <package pattern="Microsoft.NETCore.App.*" />
                  <package pattern="Microsoft.AspNetCore.App.*" />
                </packageSource>
              </packageSourceMapping>
              """ : string.Empty)}
            </configuration>
            """);
        File.WriteAllText(Path.Combine(Directory, "Sample.csproj"), $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                {targetFramework}
                <ImplicitUsings>enable</ImplicitUsings>
                <Nullable>enable</Nullable>
                <RestorePackagesPath>{Path.Combine(Directory, "packages")}</RestorePackagesPath>
                {(assemblyName is null ? string.Empty : $"<AssemblyName>{assemblyName}</AssemblyName>")}
                {extraProperties}
              </PropertyGroup>
              <ItemGroup>
                <PackageReference Include="Oproto.Cedar" Version="{PackageVersion}" />
                {extraItems}
              </ItemGroup>
            </Project>
            """);
    }
    /// <summary>The project directory.</summary>
    public string Directory { get; }
    /// <summary>The directory that holds the packed Oproto.Cedar package of the configuration under test.</summary>
    public static string PackageDirectory { get; } = Assembly.GetExecutingAssembly()
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(a => a.Key == "CedarPackageDirectory").Value!;
    /// <summary>The path of the newest Oproto.Cedar package in <see cref="PackageDirectory"/>.</summary>
    public static string PackagePath { get; } = new DirectoryInfo(PackageDirectory)
        .GetFiles("Oproto.Cedar.*.nupkg")
        .OrderByDescending(f => f.LastWriteTimeUtc)
        .FirstOrDefault()?.FullName
        ?? throw new InvalidOperationException($"No Oproto.Cedar.*.nupkg in '{PackageDirectory}'. Build the Oproto.Cedar project first.");
    private static string PackageVersion { get; } =
        Path.GetFileNameWithoutExtension(PackagePath).Substring("Oproto.Cedar.".Length);
    /// <summary>The compiled assembly of a project that was built with the default configuration, <c>bin/Debug/net10.0</c> unless another framework is given.</summary>
    public string BuiltAssemblyPath(string assemblyName, string framework = "net10.0") => Path.Combine(Directory, "bin", "Debug", framework, assemblyName + ".dll");

    /// <summary>Runs the built console project <c>dotnet &lt;assembly&gt;.dll</c> and returns the exit code and the combined output.</summary>
    public BuildResult Run(string assemblyName, string framework = "net10.0")
    {
        var startInfo = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } host ? host : "dotnet")
        {
            WorkingDirectory = Directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        startInfo.ArgumentList.Add(BuiltAssemblyPath(assemblyName, framework));
        startInfo.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        using var process = Process.Start(startInfo)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(BuildTimeout))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"The sample did not finish in {BuildTimeout}.");
        }
        process.WaitForExit();
        return new BuildResult(process.ExitCode, output.Result + error.Result);
    }

    public string BinCedar => Path.Combine(Directory, "bin", "cedar");
    public void WriteFile(string name, string text) => File.WriteAllText(Path.Combine(Directory, name), text);
    public void DeleteFile(string name) => File.Delete(Path.Combine(Directory, name));
    public string ReadFile(string path) => File.ReadAllText(Path.Combine(Directory, path), new UTF8Encoding(false));
    /// <summary>Runs <c>dotnet build</c> and returns the exit code and the combined output.</summary>
    public BuildResult Build(params string[] extraArguments)
    {
        var startInfo = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } host ? host : "dotnet")
        {
            WorkingDirectory = Directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        startInfo.ArgumentList.Add("build");
        startInfo.ArgumentList.Add("--disable-build-servers");
        startInfo.ArgumentList.Add("-nologo");
        foreach (var argument in extraArguments)
        {
            startInfo.ArgumentList.Add(argument);
        }
        // The test host runs inside MSBuild-related variables of the outer build. The sample must start clean.
        foreach (var key in startInfo.Environment.Keys.Where(k => k.StartsWith("MSBUILD", StringComparison.OrdinalIgnoreCase)).ToList())
        {
            startInfo.Environment.Remove(key);
        }
        startInfo.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        startInfo.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        startInfo.Environment["DOTNET_NOLOGO"] = "1";
        var output = new StringBuilder();
        using var process = new Process { StartInfo = startInfo };
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (output) output.AppendLine(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (output) output.AppendLine(e.Data); };
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (!process.WaitForExit(BuildTimeout))
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
            throw new TimeoutException($"dotnet build did not finish in {BuildTimeout}.{Environment.NewLine}{output}");
        }
        process.WaitForExit();
        lock (output)
        {
            return new BuildResult(process.ExitCode, output.ToString());
        }
    }
    public void Dispose()
    {
        try
        {
            System.IO.Directory.Delete(Directory, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

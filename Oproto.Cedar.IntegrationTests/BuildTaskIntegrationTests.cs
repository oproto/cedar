using System.IO.Compression;
using System.Text.Json;
namespace Oproto.Cedar.IntegrationTests;
/// <summary>
/// Builds small projects against the packed Oproto.Cedar package. This runs the real source generator, the real
/// MSBuild task and the real build/Oproto.Cedar.targets, the way a consumer gets them from NuGet.
/// </summary>
public class BuildTaskIntegrationTests
{
    private const string WidgetSource = """
        using Oproto.Cedar;
        [assembly: CedarNamespace("Sample")]
        [CedarEntity]
        public class Widget
        {
            [CedarAttribute] public string Name { get; set; } = "";
        }
        """;
    private const string NoNamespaceSource = """
        using Oproto.Cedar;
        [CedarEntity]
        public class Widget
        {
            [CedarAttribute] public string Name { get; set; } = "";
        }
        """;
    private const string PlainSource = "public class Plain { }";
    private const string SchemaFile = "Sample.cedarschema.json";
    private const string ExternalsFile = "Sample.cedarexternals.json";
    private static SampleProject CreateProject(string source, string? targetFramework = null)
    {
        var project = targetFramework is null ? new SampleProject() : new SampleProject(targetFramework);
        project.WriteFile("Source.cs", source);
        return project;
    }
    private static string Describe(BuildResult result) => $"exit code {result.ExitCode}{Environment.NewLine}{result.Output}";
    [Fact]
    public void A_BuildWritesBothFilesNextToTheBinFolder()
    {
        using var project = CreateProject(WidgetSource);
        var result = project.Build();
        result.ExitCode.Should().Be(0, Describe(result));
        File.Exists(Path.Combine(project.BinCedar, SchemaFile)).Should().BeTrue();
        File.Exists(Path.Combine(project.BinCedar, ExternalsFile)).Should().BeTrue();
        var schema = project.ReadFile(Path.Combine("bin", "cedar", SchemaFile));
        using (var document = JsonDocument.Parse(schema))
        {
            document.RootElement.GetProperty("Sample").GetProperty("entityTypes").TryGetProperty("Widget", out _).Should().BeTrue();
        }
        schema.Should().Be(ExpectedSchema + "\n");
        project.ReadFile(Path.Combine("bin", "cedar", ExternalsFile)).Should().Be(ExpectedExternals + "\n");
    }
    [Fact]
    public void B_ABuildWithoutTheFilesWritesThemAgain()
    {
        using var project = CreateProject(WidgetSource);
        project.Build().ExitCode.Should().Be(0);
        System.IO.Directory.Delete(project.BinCedar, recursive: true);
        var result = project.Build();
        result.ExitCode.Should().Be(0, Describe(result));
        File.Exists(Path.Combine(project.BinCedar, SchemaFile)).Should().BeTrue();
        File.Exists(Path.Combine(project.BinCedar, ExternalsFile)).Should().BeTrue();
    }
    [Fact]
    public void C_AProjectWithoutCedarTypesBuildsQuietlyAndWritesNothing()
    {
        using var project = CreateProject(PlainSource);
        var result = project.Build();
        result.ExitCode.Should().Be(0, Describe(result));
        result.Output.Should().Contain("0 Warning(s)").And.Contain("0 Error(s)");
        System.IO.Directory.Exists(project.BinCedar).Should().BeFalse();
    }
    [Fact]
    public void D_AGeneratorErrorFailsTheBuildAndLeavesNoFilesFromAnEarlierBuild()
    {
        using var project = CreateProject(WidgetSource);
        project.Build().ExitCode.Should().Be(0);
        File.Exists(Path.Combine(project.BinCedar, SchemaFile)).Should().BeTrue();
        project.WriteFile("Source.cs", NoNamespaceSource);
        var result = project.Build();
        result.ExitCode.Should().NotBe(0, Describe(result));
        result.Output.Should().Contain("CEDAR001");
        File.Exists(Path.Combine(project.BinCedar, SchemaFile)).Should().BeFalse();
        File.Exists(Path.Combine(project.BinCedar, ExternalsFile)).Should().BeFalse();
    }
    [Fact]
    public void E_ADowngradedGeneratorErrorStillFailsTheBuildThroughTheTask()
    {
        using var project = CreateProject(NoNamespaceSource);
        project.WriteFile(".globalconfig", "is_global = true\ndotnet_diagnostic.CEDAR001.severity = none\n");
        var result = project.Build();
        result.ExitCode.Should().NotBe(0, Describe(result));
        result.Output.Should().Contain("Oproto.Cedar:").And.Contain("declares Cedar types");
        System.IO.Directory.Exists(project.BinCedar).Should().BeFalse();
    }
    [Fact]
    public void F_GenerateCedarFragmentFalseWritesNothing()
    {
        using var project = CreateProject(WidgetSource);
        var result = project.Build("-p:GenerateCedarFragment=false");
        result.ExitCode.Should().Be(0, Describe(result));
        System.IO.Directory.Exists(project.BinCedar).Should().BeFalse();
    }
    [Fact]
    public void G_CedarFragmentOutputDirectoryChoosesTheFolder()
    {
        using var project = CreateProject(WidgetSource);
        var directory = Path.Combine(project.Directory, "elsewhere", "out");
        var result = project.Build($"-p:CedarFragmentOutputDirectory={directory}");
        result.ExitCode.Should().Be(0, Describe(result));
        File.Exists(Path.Combine(directory, SchemaFile)).Should().BeTrue();
        File.Exists(Path.Combine(directory, ExternalsFile)).Should().BeTrue();
        System.IO.Directory.Exists(project.BinCedar).Should().BeFalse();
    }
    [Fact]
    public void H_AProjectWithTargetFrameworksGetsOneFolderPerFramework()
    {
        using var project = CreateProject(WidgetSource, "<TargetFrameworks>net10.0</TargetFrameworks>");
        var result = project.Build();
        result.ExitCode.Should().Be(0, Describe(result));
        File.Exists(Path.Combine(project.BinCedar, "net10.0", SchemaFile)).Should().BeTrue();
        File.Exists(Path.Combine(project.BinCedar, "net10.0", ExternalsFile)).Should().BeTrue();
        File.Exists(Path.Combine(project.BinCedar, SchemaFile)).Should().BeFalse();
    }
    [Fact]
    public void I_ThePackageContainsTheTargetsTheTaskAndTheGenerator()
    {
        using var archive = ZipFile.OpenRead(SampleProject.PackagePath);
        var entries = archive.Entries.Select(e => e.FullName).ToList();
        entries.Should().Contain("build/Oproto.Cedar.targets");
        entries.Should().Contain("build/Oproto.Cedar.Build.dll");
        entries.Should().Contain("analyzers/dotnet/cs/Oproto.Cedar.SourceGenerator.dll");
        entries.Should().Contain("lib/net10.0/Oproto.Cedar.dll");
        entries.Should().NotContain(e => e.EndsWith("System.Reflection.Metadata.dll"));
    }
    private const string ExpectedSchema = """
        {
          "Sample": {
            "entityTypes": {
              "Widget": {
                "shape": {
                  "type": "Record",
                  "attributes": {
                    "Name": {
                      "type": "String"
                    }
                  }
                }
              }
            },
            "actions": {}
          }
        }
        """;
    private const string ExpectedExternals = """
        {
          "namespace": "Sample",
          "externalTypes": []
        }
        """;
}

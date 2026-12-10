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
    private const string PolicySource = """
        using Oproto.Cedar;
        [assembly: CedarNamespace("Sample")]
        [CedarEntity]
        public class Widget
        {
            [CedarAttribute] public string Name { get; set; } = "";
        }
        [CedarActions(Resource = typeof(Widget))]
        public static class WidgetActions
        {
            [CedarAction] public const string Read = "readWidget";
        }
        public static class WidgetPolicies
        {
            [CedarPolicy] public const string Raw = "permit (principal, action == Sample::Action::\"readWidget\", resource);";
            [CedarPolicy(Name = "typed-read")]
            public static Policy Typed => Policy.Permit(p => p.Any(), a => a.Equals(WidgetActions.Read), r => r.Is<Widget>());
        }
        public static class TypeNameUse
        {
            public const string WidgetType = Oproto.Cedar.Generated.CedarTypeNames.Entities.Widget;
            public const string ActionType = Oproto.Cedar.Generated.CedarTypeNames.ActionType;
        }
        """;
    private const string OnlyPolicySource = """
        using Oproto.Cedar;
        [assembly: CedarNamespace("Sample")]
        public static class WidgetPolicies
        {
            [CedarPolicy] public const string Raw = "permit (principal, action, resource);";
        }
        """;
    private const string OnlyPolicyNoNamespaceSource = """
        using Oproto.Cedar;
        public static class WidgetPolicies
        {
            [CedarPolicy] public const string Raw = "permit (principal, action, resource);";
        }
        """;
    private const string BrokenPolicySource = """
        using Oproto.Cedar;
        [assembly: CedarNamespace("Sample")]
        [CedarEntity]
        public class Widget
        {
            [CedarAttribute] public string Name { get; set; } = "";
        }
        public static class WidgetPolicies
        {
            [CedarPolicy] public static readonly string Raw = "permit (principal, action, resource);";
        }
        """;
    private const string PoliciesFile = "Sample.cedarpolicies.json";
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
        entries.Should().Contain("lib/net8.0/Oproto.Cedar.dll");
        entries.Should().NotContain(e => e.EndsWith("System.Reflection.Metadata.dll"));
        // The targets file, the task and the generator are in the package once, not once per target framework.
        entries.Count(e => e == "build/Oproto.Cedar.targets").Should().Be(1);
        entries.Count(e => e == "build/Oproto.Cedar.Build.dll").Should().Be(1);
        entries.Count(e => e == "analyzers/dotnet/cs/Oproto.Cedar.SourceGenerator.dll").Should().Be(1);
        entries.Where(e => e.StartsWith("lib/", StringComparison.Ordinal)).Select(e => e.Split('/')[1]).Distinct().Should().BeEquivalentTo("net8.0", "net10.0");
        // One empty dependency group per target framework: the package has no dependency.
        var nuspec = archive.Entries.Single(e => e.FullName == "Oproto.Cedar.nuspec");
        using var reader = new StreamReader(nuspec.Open());
        var text = reader.ReadToEnd();
        text.Should().Contain("<group targetFramework=\"net8.0\" />").And.Contain("<group targetFramework=\"net10.0\" />");
        text.Should().NotContain("<dependency ");
    }
    [Fact]
    public void J_AProjectWithPoliciesWritesTheManifestAndTheOtherFilesToo()
    {
        using var project = CreateProject(PolicySource);
        var result = project.Build();
        result.ExitCode.Should().Be(0, Describe(result));
        var manifest = project.ReadFile(Path.Combine("bin", "cedar", PoliciesFile));
        manifest.Should().Be(ExpectedPolicies + "\n");
        File.Exists(Path.Combine(project.BinCedar, SchemaFile)).Should().BeTrue();
        File.Exists(Path.Combine(project.BinCedar, ExternalsFile)).Should().BeTrue();
    }

    [Fact]
    public void K_AProjectWithoutPoliciesWritesNoPoliciesFile()
    {
        using var project = CreateProject(WidgetSource);
        project.Build().ExitCode.Should().Be(0);
        File.Exists(Path.Combine(project.BinCedar, PoliciesFile)).Should().BeFalse();
        System.IO.Directory.GetFiles(project.BinCedar).Should().HaveCount(2);
    }

    [Fact]
    public void L_RemovingThePoliciesRemovesTheStalePoliciesFile()
    {
        using var project = CreateProject(PolicySource);
        project.Build().ExitCode.Should().Be(0);
        File.Exists(Path.Combine(project.BinCedar, PoliciesFile)).Should().BeTrue();
        project.WriteFile("Source.cs", WidgetSource);
        var result = project.Build();
        result.ExitCode.Should().Be(0, Describe(result));
        File.Exists(Path.Combine(project.BinCedar, PoliciesFile)).Should().BeFalse();
        File.Exists(Path.Combine(project.BinCedar, SchemaFile)).Should().BeTrue();
    }

    [Fact]
    public void M_APolicyErrorFailsTheBuildAndLeavesNoFilesFromAnEarlierBuild()
    {
        using var project = CreateProject(PolicySource);
        project.Build().ExitCode.Should().Be(0);
        project.WriteFile("Source.cs", BrokenPolicySource);
        var result = project.Build();
        result.ExitCode.Should().NotBe(0, Describe(result));
        result.Output.Should().Contain("CEDAR009");
        File.Exists(Path.Combine(project.BinCedar, PoliciesFile)).Should().BeFalse();
        File.Exists(Path.Combine(project.BinCedar, SchemaFile)).Should().BeFalse();
        File.Exists(Path.Combine(project.BinCedar, ExternalsFile)).Should().BeFalse();
    }

    [Fact]
    public void N_ADowngradedErrorInAProjectWithOnlyAPolicyStillFailsTheBuildThroughTheTask()
    {
        using var project = CreateProject(OnlyPolicyNoNamespaceSource);
        project.WriteFile(".globalconfig", "is_global = true\ndotnet_diagnostic.CEDAR001.severity = none\n");
        var result = project.Build();
        result.ExitCode.Should().NotBe(0, Describe(result));
        result.Output.Should().Contain("Oproto.Cedar:").And.Contain("declares Cedar types");
        System.IO.Directory.Exists(project.BinCedar).Should().BeFalse();
    }

    [Fact]
    public void O_AProjectWithOnlyAPolicyWritesAllThreeFiles()
    {
        using var project = CreateProject(OnlyPolicySource);
        var result = project.Build();
        result.ExitCode.Should().Be(0, Describe(result));
        File.Exists(Path.Combine(project.BinCedar, PoliciesFile)).Should().BeTrue();
        File.Exists(Path.Combine(project.BinCedar, SchemaFile)).Should().BeTrue();
        File.Exists(Path.Combine(project.BinCedar, ExternalsFile)).Should().BeTrue();
    }

    [Fact]
    public void P_OptOutWritesNothing_AndTheOutputDirectoryAndTargetFrameworksFoldersGetThePoliciesFile()
    {
        using (var project = CreateProject(PolicySource))
        {
            project.Build("-p:GenerateCedarFragment=false").ExitCode.Should().Be(0);
            System.IO.Directory.Exists(project.BinCedar).Should().BeFalse();
        }
        using (var project = CreateProject(PolicySource))
        {
            var directory = Path.Combine(project.Directory, "elsewhere", "out");
            project.Build($"-p:CedarFragmentOutputDirectory={directory}").ExitCode.Should().Be(0);
            File.Exists(Path.Combine(directory, PoliciesFile)).Should().BeTrue();
            System.IO.Directory.Exists(project.BinCedar).Should().BeFalse();
        }
        using (var project = CreateProject(PolicySource, "<TargetFrameworks>net10.0</TargetFrameworks>"))
        {
            project.Build().ExitCode.Should().Be(0);
            File.Exists(Path.Combine(project.BinCedar, "net10.0", PoliciesFile)).Should().BeTrue();
            File.Exists(Path.Combine(project.BinCedar, PoliciesFile)).Should().BeFalse();
        }
    }

    // The declarations of the documentation (cedar.md): enum, record, stub, base class, action context, and typed policies that read
    // a set, an array (System.Linq), an enum and a context. It must build with the C# 12 of the .NET 8 SDK.
    private const string FullFeatureSource = """
        using System.Collections.Generic;
        using System.Linq;
        using Oproto.Cedar;
        [assembly: CedarNamespace("Billing")]
        [CedarExternal("Identity::User")]
        public sealed class UserRef
        {
            [CedarAttribute] public HashSet<string> Roles { get; set; } = new();
            [CedarAttribute] public string[] Teams { get; set; } = [];
        }
        [CedarExternal("Identity::Group")]
        public sealed class GroupRef { }
        [CedarEnum(CedarEnumRepresentation.String)]
        public enum InvoiceStatus { Draft, Sent, Paid }
        public abstract class Audited
        {
            [CedarAttribute] public string RequestId { get; set; } = "";
        }
        [CedarEntity]
        public class Invoice : Audited
        {
            [CedarAttribute] public InvoiceStatus Status { get; set; }
            [CedarAttribute] public string? Notes { get; set; }
            [CedarAttribute] public decimal Total { get; set; }
        }
        [CedarRecord]
        public class RequestContext : Audited
        {
            [CedarAttribute] public bool MfaPresent { get; set; }
        }
        [CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
        public static class InvoiceActions
        {
            [CedarAction] public const string Read = "readInvoice";
            [CedarAction(Context = typeof(RequestContext))] public const string Approve = "approveInvoice";
        }
        public static class InvoicePolicies
        {
            [CedarPolicy] public const string Raw = "permit (principal, action == Billing::Action::\"readInvoice\", resource);";
            [CedarPolicy]
            public static Policy ApproversNeedMfa() => Policy.Permit(
                    principal: p => p.Is<UserRef>(),
                    action: a => a.Equals(InvoiceActions.Approve),
                    resource: r => r.Is<Invoice>())
                .When<RequestContext>((p, r, c) => p.Roles.Contains("approver") && p.Teams.Contains("finance") && c.MfaPresent)
                .Unless((p, r) => r.Status == InvoiceStatus.Paid || (Policy.Has(r.Notes) && r.Notes == "hold"));
            [CedarPolicy]
            public static Policy ReadOrApprove => Policy.Permit(
                principal: p => p.Is<UserRef>(),
                action: a => a.In(InvoiceActions.Read, InvoiceActions.Approve),
                resource: r => r.Is<Invoice>());
        }
        public static class TypeNameUse
        {
            public const string InvoiceType = Oproto.Cedar.Generated.CedarTypeNames.Entities.Invoice;
            public const string UserType = Oproto.Cedar.Generated.CedarTypeNames.Entities.Identity_User;
            public const string ContextType = Oproto.Cedar.Generated.CedarTypeNames.CommonTypes.RequestContext;
            public const string ActionType = Oproto.Cedar.Generated.CedarTypeNames.ActionType;
        }
        """;
    [Fact]
    public void R_ANet8ConsumerOnCSharp12BuildsWithTheGeneratorAndWritesTheThreeFiles()
    {
        // net8.0 with the language version of the .NET 8 SDK. The policy source has an entity, an action (which makes the
        // generator emit CedarActionNames) and a raw and a typed policy, so every generated file is compiled under C# 12.
        using var project = CreateProject(PolicySource, "<TargetFramework>net8.0</TargetFramework><LangVersion>12.0</LangVersion>");
        var result = project.Build();
        result.ExitCode.Should().Be(0, Describe(result));
        result.Output.Should().Contain("0 Warning(s)").And.Contain("0 Error(s)");
        File.Exists(project.BuiltAssemblyPath("Sample", "net8.0")).Should().BeTrue();
        project.ReadFile(Path.Combine("bin", "cedar", SchemaFile)).Should().Contain("\"Widget\"");
        project.ReadFile(Path.Combine("bin", "cedar", ExternalsFile)).Should().Be(ExpectedExternals + "\n");
        project.ReadFile(Path.Combine("bin", "cedar", PoliciesFile)).Should().Be(ExpectedPolicies + "\n");
    }

    [Fact]
    public void S_AProjectThatTargetsNet8AndNet10GetsOneFolderPerFramework()
    {
        using var project = CreateProject(PolicySource, "<TargetFrameworks>net8.0;net10.0</TargetFrameworks><LangVersion>12.0</LangVersion>");
        var result = project.Build();
        result.ExitCode.Should().Be(0, Describe(result));
        foreach (var framework in new[] { "net8.0", "net10.0" })
        {
            File.Exists(Path.Combine(project.BinCedar, framework, SchemaFile)).Should().BeTrue(framework);
            File.Exists(Path.Combine(project.BinCedar, framework, ExternalsFile)).Should().BeTrue(framework);
            File.Exists(Path.Combine(project.BinCedar, framework, PoliciesFile)).Should().BeTrue(framework);
        }
        project.ReadFile(Path.Combine("bin", "cedar", "net8.0", SchemaFile)).Should()
            .Be(project.ReadFile(Path.Combine("bin", "cedar", "net10.0", SchemaFile)));
        File.Exists(Path.Combine(project.BinCedar, SchemaFile)).Should().BeFalse();
    }

    [Fact]
    public void T_ANet8ConsumerOnCSharp12BuildsTheDeclarationsOfTheDocumentation()
    {
        using var project = CreateProject(FullFeatureSource, "<TargetFramework>net8.0</TargetFramework><LangVersion>12.0</LangVersion>");
        var result = project.Build();
        result.ExitCode.Should().Be(0, Describe(result));
        result.Output.Should().Contain("0 Warning(s)").And.Contain("0 Error(s)");
        project.ReadFile(Path.Combine("bin", "cedar", SchemaFile)).Should().Contain("approveInvoice").And.Contain("MfaPresent");
        var policies = project.ReadFile(Path.Combine("bin", "cedar", PoliciesFile));
        policies.Should().Contain("ApproversNeedMfa").And.Contain("approver").And.Contain("finance");
        policies.Should().Contain("ReadOrApprove").And.Contain("action in [Billing::Action::\\\"readInvoice\\\", Billing::Action::\\\"approveInvoice\\\"]");
        File.Exists(Path.Combine(project.BinCedar, ExternalsFile)).Should().BeTrue();
    }

    // A contracts library that shares a base class with marked properties. It has no Cedar type, so it needs no namespace.
    private const string ContractsSource = """
        using Oproto.Cedar;
        namespace Contracts;
        [CedarEnum(CedarEnumRepresentation.String)]
        public enum Channel { Web, Api }
        public abstract class CallerContext
        {
            [CedarAttribute] public string RequestId { get; set; } = "";
            [CedarAttribute(Name = "channel")] public Channel Via { get; set; }
            [CedarAttribute] public string? Region { get; set; }
            [CedarAttribute] public string[] Scopes { get; set; } = [];
        }
        """;
    private const string ConsumerSource = """
        using Oproto.Cedar;
        [assembly: CedarNamespace("Sample")]
        [CedarRecord]
        public class ReadContext : Contracts.CallerContext
        {
            [CedarAttribute] public bool MfaPresent { get; set; }
        }
        """;
    [Fact]
    public void Q_ABaseClassOfAReferencedLibraryIsFlattenedIntoTheConsumersSchema()
    {
        using var library = new SampleProject(assemblyName: "Contracts");
        library.WriteFile("Source.cs", ContractsSource);
        var libraryResult = library.Build();
        libraryResult.ExitCode.Should().Be(0, Describe(libraryResult));
        System.IO.Directory.Exists(library.BinCedar).Should().BeFalse();
        var reference = $"<Reference Include=\"Contracts\"><HintPath>{library.BuiltAssemblyPath("Contracts")}</HintPath></Reference>";
        using var consumer = new SampleProject(extraItems: reference);
        consumer.WriteFile("Source.cs", ConsumerSource);
        var result = consumer.Build();
        result.ExitCode.Should().Be(0, Describe(result));
        using var document = JsonDocument.Parse(consumer.ReadFile(Path.Combine("bin", "cedar", SchemaFile)));
        var attributes = document.RootElement.GetProperty("Sample").GetProperty("commonTypes").GetProperty("ReadContext").GetProperty("attributes");
        attributes.EnumerateObject().Select(property => property.Name).Should().Equal("MfaPresent", "Region", "RequestId", "Scopes", "channel");
        attributes.GetProperty("Region").GetProperty("required").GetBoolean().Should().BeFalse();
        attributes.GetProperty("Scopes").GetProperty("type").GetString().Should().Be("Set");
    }

    private const string ExpectedPolicies = """
        {
          "formatVersion": 1,
          "assembly": "Sample",
          "namespace": "Sample",
          "policies": [
            {
              "name": "Raw",
              "kind": "static",
              "statement": "permit (principal, action == Sample::Action::\"readWidget\", resource);"
            },
            {
              "name": "typed-read",
              "kind": "static",
              "statement": "permit (\n    principal,\n    action == Sample::Action::\"readWidget\",\n    resource is Sample::Widget\n);"
            }
          ]
        }
        """;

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
          "formatVersion": 1,
          "assembly": "Sample",
          "namespace": "Sample",
          "externalTypes": []
        }
        """;
}

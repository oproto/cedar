using System.IO.Compression;

namespace Oproto.Cedar.IntegrationTests;

/// <summary>
/// The generated classes CedarFragment, CedarActionNames and CedarTypeNames are in the namespace &lt;AssemblyName&gt;.Cedar.Generated
/// unless the MSBuild property CedarGeneratedNamespace sets one (GitHub issue 18). These tests build against the packed package.
/// </summary>
public class GeneratedNamespaceIntegrationTests
{
    private const string Net10 = "<TargetFramework>net10.0</TargetFramework>";
    private const string Net8 = "<TargetFramework>net8.0</TargetFramework><LangVersion>12.0</LangVersion>";

    private static string Describe(BuildResult result) => $"exit code {result.ExitCode}{Environment.NewLine}{result.Output}";

    // Both libraries have the same Cedar namespace, as in the issue. Each declares an entity, an action and a policy, so every
    // generated class and all three files exist.
    private static string LibrarySource(string thing, string actionName) => $$"""
        using System.Runtime.CompilerServices;
        using Oproto.Cedar;
        [assembly: CedarNamespace("Oproto")]
        [assembly: InternalsVisibleTo("Tests")]
        [CedarEntity]
        public class {{thing}}
        {
            [CedarAttribute] public string Name { get; set; } = "";
        }
        [CedarActions(Resource = typeof({{thing}}))]
        public static class {{thing}}Actions
        {
            [CedarAction] public const string Read = "{{actionName}}";
        }
        public static class {{thing}}Policies
        {
            [CedarPolicy] public const string Raw = "permit (principal, action, resource);";
        }
        """;

    // The Tests project of the issue: it sees the internals of both libraries and uses the generated classes of both by their own namespaces.
    private const string TestsSource = """
        using PlatformNames = Platform.Cedar.Generated.CedarTypeNames;
        using TenantsNames = Tenants.Cedar.Generated.CedarTypeNames;
        public static class X
        {
            public const string A = PlatformNames.ActionType;
            public const string B = TenantsNames.ActionType;
            public static int Main()
            {
                System.Console.WriteLine("platform-action-type=" + PlatformNames.ActionType);
                System.Console.WriteLine("tenants-action-type=" + TenantsNames.ActionType);
                System.Console.WriteLine("platform-entity=" + PlatformNames.Entities.PlatformThing);
                System.Console.WriteLine("tenants-entity=" + TenantsNames.Entities.TenantThing);
                System.Console.WriteLine("platform-action=" + Platform.Cedar.Generated.CedarActionNames.PlatformThingActions.Read);
                System.Console.WriteLine("tenants-action=" + Tenants.Cedar.Generated.CedarActionNames.TenantThingActions.Read);
                System.Console.WriteLine("platform-namespace=" + Platform.Cedar.Generated.CedarFragment.Namespace);
                System.Console.WriteLine("tenants-namespace=" + Tenants.Cedar.Generated.CedarFragment.Namespace);
                System.Console.WriteLine("platform-schema-has-own-type=" + Platform.Cedar.Generated.CedarFragment.SchemaJson.Contains("PlatformThing")
                    + "," + !Platform.Cedar.Generated.CedarFragment.SchemaJson.Contains("TenantThing"));
                System.Console.WriteLine("tenants-schema-has-own-type=" + Tenants.Cedar.Generated.CedarFragment.SchemaJson.Contains("TenantThing")
                    + "," + !Tenants.Cedar.Generated.CedarFragment.SchemaJson.Contains("PlatformThing"));
                System.Console.WriteLine("platform-policies=" + Platform.Cedar.Generated.CedarFragment.PoliciesJson.Contains("Raw"));
                System.Console.WriteLine("tenants-policies=" + Tenants.Cedar.Generated.CedarFragment.PoliciesJson.Contains("Raw"));
                return 0;
            }
        }
        """;

    [Theory]
    [InlineData(Net10, "net10.0")]
    [InlineData(Net8, "net8.0")]
    public void TwoAssembliesThatShareTheirInternalsWithATestProject_BuildAndHaveTheirOwnValues(string targetFramework, string framework)
    {
        using var platform = new SampleProject(targetFramework, assemblyName: "Platform");
        platform.WriteFile("Source.cs", LibrarySource("PlatformThing", "readPlatformThing"));
        using var tenants = new SampleProject(targetFramework, assemblyName: "Tenants");
        tenants.WriteFile("Source.cs", LibrarySource("TenantThing", "readTenantThing"));

        var platformResult = platform.Build();
        var tenantsResult = tenants.Build();

        platformResult.ExitCode.Should().Be(0, Describe(platformResult));
        tenantsResult.ExitCode.Should().Be(0, Describe(tenantsResult));
        // The build task writes the three files of each library, named by the assembly.
        foreach (var (project, name) in new[] { (platform, "Platform"), (tenants, "Tenants") })
        {
            File.Exists(Path.Combine(project.BinCedar, name + ".cedarschema.json")).Should().BeTrue(name);
            File.Exists(Path.Combine(project.BinCedar, name + ".cedarexternals.json")).Should().BeTrue(name);
            File.Exists(Path.Combine(project.BinCedar, name + ".cedarpolicies.json")).Should().BeTrue(name);
        }

        var references =
            $"<Reference Include=\"Platform\"><HintPath>{platform.BuiltAssemblyPath("Platform", framework)}</HintPath></Reference>"
            + $"<Reference Include=\"Tenants\"><HintPath>{tenants.BuiltAssemblyPath("Tenants", framework)}</HintPath></Reference>";
        using var tests = new SampleProject(targetFramework, assemblyName: "Tests", extraItems: references, extraProperties: "<OutputType>Exe</OutputType>");
        tests.WriteFile("Source.cs", TestsSource);

        var testsResult = tests.Build();

        testsResult.ExitCode.Should().Be(0, Describe(testsResult));
        testsResult.Output.Should().NotContain("CS0433");
        var run = tests.Run("Tests", framework);
        run.ExitCode.Should().Be(0, Describe(run));
        var lines = run.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        lines.Should().Equal(
            "platform-action-type=Oproto::Action",
            "tenants-action-type=Oproto::Action",
            "platform-entity=Oproto::PlatformThing",
            "tenants-entity=Oproto::TenantThing",
            "platform-action=readPlatformThing",
            "tenants-action=readTenantThing",
            "platform-namespace=Oproto",
            "tenants-namespace=Oproto",
            "platform-schema-has-own-type=True,True",
            "tenants-schema-has-own-type=True,True",
            "platform-policies=True",
            "tenants-policies=True");
    }

    [Fact]
    public void TheOldSharedNamespaceIsGone()
    {
        using var project = new SampleProject(assemblyName: "Platform");
        project.WriteFile("Source.cs", LibrarySource("PlatformThing", "readPlatformThing") + "\npublic static class Old { public const string V = Oproto.Cedar.Generated.CedarTypeNames.ActionType; }\n");

        var result = project.Build();

        result.ExitCode.Should().NotBe(0, Describe(result));
        result.Output.Should().Contain("CS0234").And.Contain("Generated");
    }

    // ---- the namespace comes from the assembly name -------------------------------------------------------------

    private const string UseDefault = """
        using Oproto.Cedar;
        [assembly: CedarNamespace("Sample")]
        [CedarEntity] public class Widget { [CedarAttribute] public string Name { get; set; } = ""; }
        [CedarActions(Resource = typeof(Widget))]
        public static class WidgetActions { [CedarAction] public const string Read = "readWidget"; }
        public static class Use
        {
            public const string A = NS.CedarTypeNames.ActionType;
            public const string B = NS.CedarActionNames.WidgetActions.Read;
            public const string C = NS.CedarFragment.Namespace;
        }
        """;

    [Theory]
    [InlineData("My-App", "My_App")]
    [InlineData("Acme.2Go", "Acme._2Go")]
    [InlineData("Foo.class", "Foo._class")]
    [InlineData("Billing.Api", "Billing.Api")]
    [InlineData("1st", "_1st")]
    public void TheDefaultNamespaceIsTheSanitizedAssemblyName(string assemblyName, string namespacePrefix)
    {
        using var project = new SampleProject(assemblyName: assemblyName);
        // Aliases are resolved from the global namespace with the alias form, which needs a using at the top of the file.
        project.WriteFile("Source.cs", "using NS = global::" + namespacePrefix + ".Cedar.Generated;\n" + UseDefault);

        var result = project.Build();

        result.ExitCode.Should().Be(0, Describe(result));
        // The files are named by the assembly name, not by the namespace.
        File.Exists(Path.Combine(project.BinCedar, assemblyName + ".cedarschema.json")).Should().BeTrue();
        File.Exists(Path.Combine(project.BinCedar, assemblyName + ".cedarexternals.json")).Should().BeTrue();
    }

    // ---- the override -----------------------------------------------------------------------------------------------

    private static string UseNamespace(string generatedNamespace) =>
        UseDefault.Replace("NS.", generatedNamespace + ".");

    [Theory]
    [InlineData(Net10)]
    [InlineData(Net8)]
    public void CedarGeneratedNamespaceInTheProjectFileReplacesTheDefault(string targetFramework)
    {
        using var project = new SampleProject(targetFramework, extraProperties: "<CedarGeneratedNamespace>Custom.Names</CedarGeneratedNamespace>");
        project.WriteFile("Source.cs", UseNamespace("Custom.Names"));

        var result = project.Build();

        result.ExitCode.Should().Be(0, Describe(result));
        result.Output.Should().Contain("0 Warning(s)");
        File.Exists(Path.Combine(project.BinCedar, "Sample.cedarschema.json")).Should().BeTrue();
        File.Exists(Path.Combine(project.BinCedar, "Sample.cedarexternals.json")).Should().BeTrue();
    }

    [Fact]
    public void CedarGeneratedNamespaceOnTheCommandLineReplacesTheDefault()
    {
        using var project = new SampleProject();
        project.WriteFile("Source.cs", UseNamespace("Other.Place"));

        var result = project.Build("-p:CedarGeneratedNamespace=Other.Place");

        result.ExitCode.Should().Be(0, Describe(result));
        File.Exists(Path.Combine(project.BinCedar, "Sample.cedarschema.json")).Should().BeTrue();
    }

    [Fact]
    public void ChangingTheProperty_BetweenTwoBuilds_GeneratesTheClassesAgainInTheNewNamespace()
    {
        using var project = new SampleProject();
        project.WriteFile("Source.cs", UseNamespace("First.Place"));
        var first = project.Build("-p:CedarGeneratedNamespace=First.Place");
        first.ExitCode.Should().Be(0, Describe(first));

        project.WriteFile("Source.cs", UseNamespace("Second.Place"));
        var second = project.Build("-p:CedarGeneratedNamespace=Second.Place");

        second.ExitCode.Should().Be(0, Describe(second));

        // And back to the default, with no source change.
        project.WriteFile("Source.cs", UseNamespace("Sample.Cedar.Generated"));
        var third = project.Build();
        third.ExitCode.Should().Be(0, Describe(third));
        File.Exists(Path.Combine(project.BinCedar, "Sample.cedarschema.json")).Should().BeTrue();
    }

    [Fact]
    public void TheSameSourceAfterAPropertyChange_NoLongerFindsTheOldNamespace()
    {
        using var project = new SampleProject();
        project.WriteFile("Source.cs", UseNamespace("First.Place"));
        project.Build("-p:CedarGeneratedNamespace=First.Place").ExitCode.Should().Be(0);

        var result = project.Build("-p:CedarGeneratedNamespace=Second.Place");

        result.ExitCode.Should().NotBe(0, Describe(result));
        result.Output.Should().Contain("First");
    }

    [Theory]
    [InlineData("1bad")]
    [InlineData("a..b")]
    [InlineData("My-App")]
    [InlineData("a.class")]
    public void AnInvalidCedarGeneratedNamespaceFailsTheBuildWithCedar014AndWritesNoFiles(string value)
    {
        using var project = new SampleProject();
        project.WriteFile("Source.cs", "using Oproto.Cedar;\n[assembly: CedarNamespace(\"Sample\")]\n[CedarEntity] public class Widget { }\n");
        // A valid build first, so that stale files would show.
        project.Build().ExitCode.Should().Be(0);
        File.Exists(Path.Combine(project.BinCedar, "Sample.cedarschema.json")).Should().BeTrue();

        var result = project.Build($"-p:CedarGeneratedNamespace={value}");

        result.ExitCode.Should().NotBe(0, Describe(result));
        result.Output.Should().Contain("CEDAR014").And.Contain("CedarGeneratedNamespace");
        File.Exists(Path.Combine(project.BinCedar, "Sample.cedarschema.json")).Should().BeFalse();
        File.Exists(Path.Combine(project.BinCedar, "Sample.cedarexternals.json")).Should().BeFalse();
    }

    [Fact]
    public void ThePackageTargetsMakeThePropertyVisibleToTheGenerator()
    {
        using var archive = ZipFile.OpenRead(SampleProject.PackagePath);
        using var reader = new StreamReader(archive.GetEntry("build/Oproto.Cedar.targets")!.Open());
        reader.ReadToEnd().Should().Contain("<CompilerVisibleProperty Include=\"CedarGeneratedNamespace\" />");
    }
}

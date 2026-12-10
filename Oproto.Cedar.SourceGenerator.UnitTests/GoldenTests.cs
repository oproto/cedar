namespace Oproto.Cedar.SourceGenerator.UnitTests;

/// <summary>
/// The generator output for whole sample projects, compared as text with the hand-maintained files in Golden/.
/// The files are the expected output: change them on purpose when the output format changes, never by copying a failing result.
/// </summary>
public class GoldenTests
{
    private static string SourceFor(string name) => name switch
    {
        "invoice" => Sources.Invoice,
        "inline-record" => Sources.InlineRecord,
        "stub-with-shape" => Sources.StubWithShape,
        "actions-constants" => Sources.Actions,
        "actions-enum" => Sources.EnumActions,
        "actions-both" => Sources.BothActionStyles,
        "actions-multi" => Sources.MultiTypeActions,
        "typenames-keyword" => Sources.TypeNamesProject,
        "typenames-only-stubs" => Sources.OnlyStubs,
        "policies-raw" => Sources.RawPolicies,
        "policies-typed" => Sources.TypedPolicies,
        "policies-example" => Sources.ExamplePolicies,
        "policies-action-sets" => Sources.ActionSetPolicySamples,
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    [Theory]
    [InlineData("invoice")]
    [InlineData("inline-record")]
    [InlineData("stub-with-shape")]
    [InlineData("actions-constants")]
    [InlineData("actions-enum")]
    [InlineData("actions-both")]
    [InlineData("actions-multi")]
    [InlineData("policies-raw")]
    [InlineData("policies-typed")]
    public void Output_MatchesTheGoldenFiles(string name)
    {
        var run = GeneratorHarness.Run(SourceFor(name));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        run.SchemaJson.Should().Be(GoldenFiles.Read(name + ".cedarschema.json"));
        run.ExternalsJson.Should().Be(GoldenFiles.Read(name + ".cedarexternals.json"));
    }

    [Theory]
    [InlineData("actions-constants")]
    [InlineData("actions-enum")]
    [InlineData("actions-both")]
    [InlineData("actions-multi")]
    [InlineData("policies-typed")]
    public void ActionNames_MatchTheGoldenFiles(string name)
    {
        var run = GeneratorHarness.Run(SourceFor(name));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        run.ActionNamesSource.Should().NotBeNull();
        GoldenFiles.Normalize(run.ActionNamesSource!).Should().Be(GoldenFiles.Read(name + ".cedaractionnames.cs.txt"));
    }

    [Theory]
    [InlineData("invoice")]
    [InlineData("stub-with-shape")]
    [InlineData("typenames-keyword")]
    [InlineData("typenames-only-stubs")]
    public void TypeNames_MatchTheGoldenFiles(string name)
    {
        var run = GeneratorHarness.Run(SourceFor(name));
        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        run.TypeNamesSource.Should().NotBeNull();
        GoldenFiles.Normalize(run.TypeNamesSource!).Should().Be(GoldenFiles.Read(name + ".cedartypenames.cs.txt"));
    }
    [Theory]
    [InlineData("policies-raw")]
    [InlineData("policies-typed")]
    [InlineData("policies-example")]
    [InlineData("policies-action-sets")]
    public void PolicyManifest_MatchesTheGoldenFiles(string name)
    {
        var run = GeneratorHarness.Run(SourceFor(name));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        run.PoliciesJson.Should().NotBeNull();
        run.PoliciesJson.Should().Be(GoldenFiles.Read(name + ".cedarpolicies.json"));
    }

    [Theory]
    [InlineData("invoice")]
    [InlineData("inline-record")]
    [InlineData("stub-with-shape")]
    public void ProjectsWithoutActions_EmitNoActionNamesAndNoPolicies(string name)
    {
        var run = GeneratorHarness.Run(SourceFor(name));

        run.ActionNamesSource.Should().BeNull();
        run.PoliciesJson.Should().BeNull();
        run.SchemaJson.Should().Contain("\"actions\": {}");
    }

    [Fact]
    public void ExampleProject_MatchesTheExampleGoldenFiles()
    {
        // examples/Oproto.Cedar.Examples/Billing.cs is linked into the test output by the project file.
        var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Examples", "Billing.cs"));
        var run = GeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        run.SchemaJson.Should().Be(GoldenFiles.Read("example.cedarschema.json"));
        run.ExternalsJson.Should().Be(GoldenFiles.Read("example.cedarexternals.json"));
        run.PoliciesJson.Should().Be(GoldenFiles.Read("example.cedarpolicies.json"));
        run.ActionNamesSource.Should().NotBeNull();
        GoldenFiles.Normalize(run.ActionNamesSource!).Should().Be(GoldenFiles.Read("example.cedaractionnames.cs.txt"));
        run.TypeNamesSource.Should().NotBeNull();
        GoldenFiles.Normalize(run.TypeNamesSource!).Should().Be(GoldenFiles.Read("example.cedartypenames.cs.txt"));
    }

    [Theory]
    [InlineData("invoice.cedarschema.json")]
    [InlineData("invoice.cedarexternals.json")]
    [InlineData("inline-record.cedarschema.json")]
    [InlineData("inline-record.cedarexternals.json")]
    [InlineData("stub-with-shape.cedarschema.json")]
    [InlineData("stub-with-shape.cedarexternals.json")]
    [InlineData("actions-constants.cedarschema.json")]
    [InlineData("actions-constants.cedarexternals.json")]
    [InlineData("actions-enum.cedarschema.json")]
    [InlineData("actions-enum.cedarexternals.json")]
    [InlineData("actions-both.cedarschema.json")]
    [InlineData("actions-both.cedarexternals.json")]
    [InlineData("actions-multi.cedarschema.json")]
    [InlineData("actions-multi.cedarexternals.json")]
    [InlineData("policies-raw.cedarschema.json")]
    [InlineData("policies-raw.cedarexternals.json")]
    [InlineData("policies-raw.cedarpolicies.json")]
    [InlineData("policies-typed.cedarschema.json")]
    [InlineData("policies-typed.cedarexternals.json")]
    [InlineData("policies-typed.cedarpolicies.json")]
    [InlineData("policies-example.cedarpolicies.json")]
    [InlineData("inheritance.cedarschema.json")]
    [InlineData("inheritance.cedarexternals.json")]
    [InlineData("example.cedarschema.json")]
    [InlineData("example.cedarexternals.json")]
    [InlineData("example.cedarpolicies.json")]
    public void GoldenFiles_AreValidJson(string fileName)
    {
        var parse = () => System.Text.Json.JsonDocument.Parse(GoldenFiles.Read(fileName));

        parse.Should().NotThrow();
    }

    [Fact]
    public void Output_IsIdenticalOnEveryRun()
    {
        var first = GeneratorHarness.Run(Sources.Invoice);
        var second = GeneratorHarness.Run(Sources.Invoice);

        first.CompilationErrors.Should().BeEmpty();
        second.CompilationErrors.Should().BeEmpty();
        second.SchemaJson.Should().Be(first.SchemaJson);
        second.ExternalsJson.Should().Be(first.ExternalsJson);
        second.GeneratedSource.Should().Be(first.GeneratedSource);
    }

    [Fact]
    public void PolicyOutput_IsIdenticalOnEveryRun_AndDoesNotDependOnTheFileOrder()
    {
        var first = GeneratorHarness.Run(Sources.TypedPolicies);
        var second = GeneratorHarness.Run(Sources.TypedPolicies);
        var split = GeneratorHarness.Run(new[]
        {
            "using Oproto.Cedar;\n[assembly: CedarNamespace(\"T\")]\nnamespace Sample { public static class Z { [CedarPolicy] public const string Zed = \"permit (principal, action, resource);\"; } }",
            "using Oproto.Cedar;\nnamespace Sample { public static class A { [CedarPolicy] public const string Alpha = \"forbid (principal, action, resource);\"; } }",
        });
        var reversed = GeneratorHarness.Run(new[]
        {
            "using Oproto.Cedar;\nnamespace Sample { public static class A { [CedarPolicy] public const string Alpha = \"forbid (principal, action, resource);\"; } }",
            "using Oproto.Cedar;\n[assembly: CedarNamespace(\"T\")]\nnamespace Sample { public static class Z { [CedarPolicy] public const string Zed = \"permit (principal, action, resource);\"; } }",
        });

        second.PoliciesJson.Should().Be(first.PoliciesJson);
        split.Diagnostics.Should().BeEmpty();
        reversed.PoliciesJson.Should().Be(split.PoliciesJson);
        split.PoliciesJson.Should().Contain("\"name\": \"Alpha\"").And.Contain("\"name\": \"Zed\"");
        split.PoliciesJson!.IndexOf("Alpha", StringComparison.Ordinal).Should().BeLessThan(split.PoliciesJson.IndexOf("Zed", StringComparison.Ordinal));
    }

    [Fact]
    public void ActionOutput_IsIdenticalOnEveryRun_AndDoesNotDependOnTheFileOrder()
    {
        var first = GeneratorHarness.Run(Sources.BothActionStyles);
        var second = GeneratorHarness.Run(Sources.BothActionStyles);
        var split = GeneratorHarness.Run(new[]
        {
            "using Oproto.Cedar;\n[assembly: CedarNamespace(\"Billing\")]\nnamespace Sample { [CedarActions] public static class ZActions { [CedarAction] public const string Z = \"z\"; } }",
            "using Oproto.Cedar;\nnamespace Sample { [CedarActions] public static class AActions { [CedarAction] public const string A = \"a\"; } }",
        });
        var reversed = GeneratorHarness.Run(new[]
        {
            "using Oproto.Cedar;\nnamespace Sample { [CedarActions] public static class AActions { [CedarAction] public const string A = \"a\"; } }",
            "using Oproto.Cedar;\n[assembly: CedarNamespace(\"Billing\")]\nnamespace Sample { [CedarActions] public static class ZActions { [CedarAction] public const string Z = \"z\"; } }",
        });

        second.SchemaJson.Should().Be(first.SchemaJson);
        second.ActionNamesSource.Should().Be(first.ActionNamesSource);
        split.Diagnostics.Should().BeEmpty();
        reversed.SchemaJson.Should().Be(split.SchemaJson);
        reversed.ActionNamesSource.Should().Be(split.ActionNamesSource);
    }
}

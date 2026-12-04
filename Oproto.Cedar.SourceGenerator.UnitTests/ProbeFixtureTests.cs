namespace Oproto.Cedar.SourceGenerator.UnitTests;
/// <summary>
/// Pins the hand-copied fragment folder tests/fixtures/cedar/probe-empty-applies-to to the real generator output. The folder
/// is a probe for Verified Permissions, see docs/merge/verify-with-verified-permissions.md: it has actions whose
/// <c>appliesTo</c> has an empty <c>principalTypes</c> or <c>resourceTypes</c> array.
/// </summary>
public class ProbeFixtureTests
{
    /// <summary>The source of the probe. The compilation is named Probe, like the files of the fixture.</summary>
    public const string Source = """
        using Oproto.Cedar;

        [assembly: CedarNamespace("Probe")]

        namespace Probe
        {
            [CedarEntity]
            public class Subject
            {
                [CedarAttribute] public string Name { get; set; } = "";
            }

            [CedarActions]
            public static class ProbeActions
            {
                [CedarAction] public const string NoPrincipalNoResource = "probeNoPrincipalNoResource";

                [CedarAction(Principal = typeof(Subject))] public const string NoResource = "probeNoResource";
            }
        }
        """;

    private static string Fixture(string fileName) =>
        GoldenFiles.Normalize(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "probe-empty-applies-to", fileName)));

    [Fact]
    public void FixtureFilesAreTheGeneratorOutputForTheProbeSource()
    {
        var run = GeneratorHarness.Run(GeneratorHarness.CreateCompilation(Source, assemblyName: "Probe"));
        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        run.SchemaJson.Should().Be(Fixture("Probe.cedarschema.json"));
        run.ExternalsJson.Should().Be(Fixture("Probe.cedarexternals.json"));
        run.PoliciesJson.Should().BeNull();
    }

    [Fact]
    public void ProbeHasTheEmptyArraysItIsMeantToExercise()
    {
        var run = GeneratorHarness.Run(GeneratorHarness.CreateCompilation(Source, assemblyName: "Probe"));
        using var schema = System.Text.Json.JsonDocument.Parse(run.SchemaJson!);
        var actions = schema.RootElement.GetProperty("Probe").GetProperty("actions");
        var both = actions.GetProperty("probeNoPrincipalNoResource").GetProperty("appliesTo");
        both.GetProperty("principalTypes").GetArrayLength().Should().Be(0);
        both.GetProperty("resourceTypes").GetArrayLength().Should().Be(0);
        var onlyResource = actions.GetProperty("probeNoResource").GetProperty("appliesTo");
        onlyResource.GetProperty("principalTypes").EnumerateArray().Select(e => e.GetString()).Should().Equal("Probe::Subject");
        onlyResource.GetProperty("resourceTypes").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public void FixtureFilesHaveOneTrailingNewlineAndNoCarriageReturn()
    {
        foreach (var name in new[] { "Probe.cedarschema.json", "Probe.cedarexternals.json" })
        {
            var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "probe-empty-applies-to", name));
            text.Should().EndWith("}\n").And.NotEndWith("\n\n").And.NotContain("\r");
        }
    }
}

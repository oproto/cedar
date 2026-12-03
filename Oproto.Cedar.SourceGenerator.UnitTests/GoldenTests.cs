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
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    [Theory]
    [InlineData("invoice")]
    [InlineData("inline-record")]
    [InlineData("stub-with-shape")]
    public void Output_MatchesTheGoldenFiles(string name)
    {
        var run = GeneratorHarness.Run(SourceFor(name));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        run.SchemaJson.Should().Be(GoldenFiles.Read(name + ".cedarschema.json"));
        run.ExternalsJson.Should().Be(GoldenFiles.Read(name + ".cedarexternals.json"));
    }

    [Fact]
    public void ExampleProject_MatchesTheInvoiceGoldenFiles()
    {
        // examples/Oproto.Cedar.Examples/Billing.cs is linked into the test output by the project file.
        var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Examples", "Billing.cs"));
        var run = GeneratorHarness.Run(source);
        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        run.SchemaJson.Should().Be(GoldenFiles.Read("invoice.cedarschema.json"));
        run.ExternalsJson.Should().Be(GoldenFiles.Read("invoice.cedarexternals.json"));
    }

    [Theory]
    [InlineData("invoice.cedarschema.json")]
    [InlineData("invoice.cedarexternals.json")]
    [InlineData("inline-record.cedarschema.json")]
    [InlineData("inline-record.cedarexternals.json")]
    [InlineData("stub-with-shape.cedarschema.json")]
    [InlineData("stub-with-shape.cedarexternals.json")]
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
}

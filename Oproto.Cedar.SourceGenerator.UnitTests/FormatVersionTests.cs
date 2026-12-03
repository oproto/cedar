using System.Text.Json;
namespace Oproto.Cedar.SourceGenerator.UnitTests;

/// <summary>The externals file and the policy manifest start with the format version and the assembly name.</summary>
public class FormatVersionTests
{
    private const string Source = """
        using Oproto.Cedar;
        [assembly: CedarNamespace("Billing")]
        [CedarEntity] public class Invoice { [CedarAttribute] public string Number { get; set; } = ""; }
        [CedarEntity(MemberOf = "Identity::Group")] public class Receipt { }
        public static class Policies
        {
            [CedarPolicy] public const string A = "forbid (principal, action, resource);";
        }
        """;

    private static GeneratorRun RunAs(string assemblyName) =>
        GeneratorHarness.Run(GeneratorHarness.CreateCompilation(Source, assemblyName));

    [Fact]
    public void BothFiles_StartWithFormatVersionOneAndTheAssemblyName()
    {
        var run = RunAs("Billing.Contracts");
        foreach (var json in new[] { run.ExternalsJson!, run.PoliciesJson! })
        {
            using var document = JsonDocument.Parse(json);
            var members = document.RootElement.EnumerateObject().ToList();
            members[0].Name.Should().Be("formatVersion");
            members[0].Value.ValueKind.Should().Be(JsonValueKind.Number);
            members[0].Value.GetRawText().Should().Be("1");
            members[1].Name.Should().Be("assembly");
            members[1].Value.GetString().Should().Be("Billing.Contracts");
            members[2].Name.Should().Be("namespace");
        }
    }

    [Fact]
    public void TheSchema_HasNoFormatVersionOrAssembly()
    {
        var run = RunAs("Billing.Contracts");
        run.SchemaJson.Should().NotContain("formatVersion").And.NotContain("Billing.Contracts");
        using var document = JsonDocument.Parse(run.SchemaJson!);
        document.RootElement.EnumerateObject().Select(p => p.Name).Should().Equal("Billing");
    }

    [Fact]
    public void NeitherFile_ContainsAPackageVersion()
    {
        var run = RunAs("Billing.Contracts");
        foreach (var json in new[] { run.ExternalsJson!, run.PoliciesJson! })
        {
            json.ToLowerInvariant().Should().NotContain("version\": \"").And.NotContain("0.0.0-dev");
            JsonDocument.Parse(json).RootElement.EnumerateObject().Select(p => p.Name)
                .Should().NotContain(new[] { "version", "packageVersion", "generatorVersion" });
        }
    }

    [Fact]
    public void ChangingOnlyTheAssemblyName_ChangesOnlyTheAssemblyMember()
    {
        var one = RunAs("One");
        var two = RunAs("Two");
        one.SchemaJson.Should().Be(two.SchemaJson);
        one.ExternalsJson.Should().NotBe(two.ExternalsJson);
        Strip(one.ExternalsJson!, "One").Should().Be(Strip(two.ExternalsJson!, "Two"));
        Strip(one.PoliciesJson!, "One").Should().Be(Strip(two.PoliciesJson!, "Two"));
    }

    private static string Strip(string json, string assemblyName)
    {
        var line = "  \"assembly\": \"" + assemblyName + "\",\n";
        json.Should().Contain(line);
        return json.Replace(line, "");
    }
}

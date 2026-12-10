namespace Oproto.Cedar.Merge.UnitTests;

public class PublicApiTests
{
    [Fact]
    public void AssemblyNameMatchesProjectName()
    {
        typeof(CedarMerger).Assembly.GetName().Name.Should().Be("Oproto.Cedar.Merge");
    }

    [Fact]
    public void EveryCodeIsUniqueAndHasTheCedarmPrefix()
    {
        var codes = typeof(MergeCodes).GetFields().Select(f => (string)f.GetRawConstantValue()!).ToList();

        codes.Should().OnlyHaveUniqueItems();
        codes.Should().OnlyContain(c => c.StartsWith("CEDARM", StringComparison.Ordinal) && c.Length == 9);
        codes.Should().BeEquivalentTo(new[]
        {
            "CEDARM001", "CEDARM002", "CEDARM003", "CEDARM004", "CEDARM005", "CEDARM010", "CEDARM011", "CEDARM020", "CEDARM021", "CEDARM022",
            "CEDARM030", "CEDARM031", "CEDARM032", "CEDARM033", "CEDARM034", "CEDARM035", "CEDARM040", "CEDARM101", "CEDARM102",
        });
    }

    [Fact]
    public void MergeWithDefaultOptionsUsesVerifiedPermissions()
    {
        CedarMerger.Merge(Array.Empty<FragmentSource>()).Report.Profile.Should().Be("verified-permissions");
        new MergeOptions().Profile.Name.Should().Be("verified-permissions");
    }

    [Fact]
    public void MergeDoesNotNeedTheFileSystem()
    {
        // The sources carry display paths that do not exist. The merge only prints them.
        var source = new FragmentSource("a", Frag.Schema(Frag.Ns("Billing")), Frag.Externals("Billing", "a"))
        {
            SchemaFile = "/does/not/exist.cedarschema.json",
        };

        var result = CedarMerger.Merge(new[] { source });

        result.Succeeded.Should().BeTrue();
        result.Report.Sources[0].SchemaFile.Should().Be("/does/not/exist.cedarschema.json");
    }
}

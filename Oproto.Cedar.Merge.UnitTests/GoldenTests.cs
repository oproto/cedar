namespace Oproto.Cedar.Merge.UnitTests;

/// <summary>
/// Compares the merge of the two sample sources with golden files that were written by hand (the schema, the
/// manifest and the put-schema file were derived with jq, not with this library).
/// </summary>
public class GoldenTests
{
    private static readonly MergeResult Result = CedarMerger.Merge(Fixture.Load());

    [Fact]
    public void SampleSourcesMerge()
    {
        Result.Succeeded.Should().BeTrue(string.Join("; ", Result.Diagnostics.Select(d => d.Message)));
    }

    [Fact]
    public void MergedSchemaMatchesTheGoldenFile()
    {
        Result.SchemaJson.Should().Be(Fixture.Golden("merged.cedarschema.json"));
    }

    [Fact]
    public void MergedManifestMatchesTheGoldenFile()
    {
        Result.PolicyManifestJson.Should().Be(Fixture.Golden("merged.cedarpolicies.json"));
    }

    [Fact]
    public void ReportMatchesTheGoldenFile()
    {
        Result.Report.ToJson().Should().Be(Fixture.Golden("merged.report.json"));
    }

    [Fact]
    public void PutSchemaMatchesTheGoldenFile()
    {
        Result.PutSchemaJson().Should().Be(Fixture.Golden("merged.putschema.json"));
    }
}

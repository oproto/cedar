namespace Oproto.Cedar.Merge.UnitTests;

internal static class MergeAssertions
{
    public static MergeDiagnostic Single(this MergeResult result, string code)
    {
        result.Succeeded.Should().BeFalse();
        var matches = result.Diagnostics.Where(d => d.Code == code).ToList();
        matches.Should().ContainSingle($"exactly one {code} is expected, got: {string.Join("; ", result.Diagnostics.Select(d => d.Code + " " + d.Message))}");
        return matches[0];
    }

    public static void ShouldSucceed(this MergeResult result)
    {
        result.Succeeded.Should().BeTrue(string.Join("; ", result.Diagnostics.Select(d => d.Code + " " + d.Message)));
        result.SchemaJson.Should().NotBeNull();
    }

    public static void ShouldHaveNoOutputs(this MergeResult result)
    {
        result.SchemaJson.Should().BeNull();
        result.PolicyManifestJson.Should().BeNull();
        result.PutSchemaJson().Should().BeNull();
        result.PolicyStatements().Should().BeNull();
    }
}

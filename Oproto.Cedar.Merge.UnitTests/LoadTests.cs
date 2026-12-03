using static Oproto.Cedar.Merge.UnitTests.Frag;

namespace Oproto.Cedar.Merge.UnitTests;

public class LoadTests
{
    private static readonly string EmptySchema = Schema(Ns("Billing"));

    [Fact]
    public void MissingFormatVersionIsReportedForExternalsAndPolicies()
    {
        var externals = "{\"assembly\":\"a\",\"namespace\":\"Billing\",\"externalTypes\":[]}";
        var policies = "{\"assembly\":\"a\",\"namespace\":\"Billing\",\"policies\":[]}";
        var source = new FragmentSource("a", EmptySchema, externals, policies);

        var result = Run(source);

        var diagnostics = result.Diagnostics.Where(d => d.Code == MergeCodes.UnsupportedFormatVersion).ToList();
        diagnostics.Should().HaveCount(2);
        diagnostics.Should().OnlyContain(d => d.Path == "/formatVersion" && d.Sources.Count == 1 && d.Sources[0] == "a");
        diagnostics[0].Message.Should().Contain("missing");
        result.ShouldHaveNoOutputs();
    }

    [Theory]
    [InlineData("2")]
    [InlineData("\"1\"")]
    [InlineData("1.0")]
    [InlineData("true")]
    [InlineData("null")]
    public void FormatVersionThatIsNotTheIntegerOneIsReported(string value)
    {
        var externals = "{\"formatVersion\":" + value + ",\"assembly\":\"a\",\"namespace\":\"Billing\",\"externalTypes\":[]}";

        var diagnostic = Run(new FragmentSource("a", EmptySchema, externals)).Single(MergeCodes.UnsupportedFormatVersion);

        diagnostic.Message.Should().Contain("\"formatVersion\": 1");
    }

    [Fact]
    public void FormatVersionOneIsAccepted()
    {
        Run(Source("a", EmptySchema)).ShouldSucceed();
    }

    [Fact]
    public void AssemblyMismatchIsAWarningAndDoesNotFailTheMerge()
    {
        var source = Source("a", EmptySchema, externals: Externals("Billing", "Other"), assemblyName: "Billing.Contracts");

        var result = Run(source);

        result.ShouldSucceed();
        var warning = result.Diagnostics.Should().ContainSingle().Subject;
        warning.Code.Should().Be(MergeCodes.AssemblyMismatch);
        warning.Severity.Should().Be(MergeSeverity.Warning);
        warning.Message.Should().Contain("Other").And.Contain("Billing.Contracts");
        result.Report.Counts.Warnings.Should().Be(1);
        result.Report.Counts.Errors.Should().Be(0);
    }

    [Fact]
    public void AssemblyMismatchIsReportedForThePolicyFileToo()
    {
        var source = Source("a", EmptySchema, policies: Policies("Billing", "Other"), externals: Externals("Billing", "a"), assemblyName: "a");

        var result = Run(source);

        result.Diagnostics.Should().ContainSingle(d => d.Code == MergeCodes.AssemblyMismatch && d.Message.Contains("policies"));
    }

    [Fact]
    public void AssemblyIsNotComparedWithoutAnAssemblyName()
    {
        var source = Source("a", EmptySchema, externals: Externals("Billing", "Anything"));

        Run(source).Diagnostics.Should().BeEmpty();
    }

    [Fact]
    public void MatchingAssemblyGivesNoWarning()
    {
        var source = Source("a", EmptySchema, externals: Externals("Billing", "A.B"), assemblyName: "A.B");

        Run(source).Diagnostics.Should().BeEmpty();
    }

    [Theory]
    [InlineData("schema")]
    [InlineData("externals")]
    [InlineData("policies")]
    public void InvalidJsonIsReportedForEachFile(string file)
    {
        var schema = file == "schema" ? "{ not json" : EmptySchema;
        var externals = file == "externals" ? "[1,2" : Externals("Billing", "a");
        var policies = file == "policies" ? "" : Policies("Billing", "a");

        var diagnostic = Run(new FragmentSource("a", schema, externals, policies)).Single(MergeCodes.InvalidJson);

        diagnostic.Sources.Should().Equal("a");
        diagnostic.Message.Should().Contain(file);
    }

    [Fact]
    public void DuplicateMemberNamesAreInvalidJson()
    {
        var schema = "{\"Billing\":{\"entityTypes\":{},\"entityTypes\":{}}}";

        Run(Source("a", schema)).Single(MergeCodes.InvalidJson);
    }

    [Fact]
    public void CommentsAndTrailingCommasAreInvalidJson()
    {
        Run(Source("a", "{ /* c */ }")).Single(MergeCodes.InvalidJson);
        Run(Source("a", "{\"Billing\":{},}")).Single(MergeCodes.InvalidJson);
    }

    [Fact]
    public void TooDeepNestingIsInvalidJson()
    {
        var deep = new string('[', 70) + new string(']', 70);

        Run(Source("a", deep)).Single(MergeCodes.InvalidJson);
    }

    [Fact]
    public void AllLoadErrorsOfAllSourcesAreReportedAndNothingElseRuns()
    {
        var a = Source("a", "nope");
        var b = Source("b", Schema(Ns("Billing", Entity("X", memberOf: Names("Missing::Y")))), externals: "also nope");

        var result = Run(a, b);

        result.Diagnostics.Select(d => (d.Code, d.Sources[0])).Should().Equal(
            (MergeCodes.InvalidJson, "a"),
            (MergeCodes.InvalidJson, "b"));
    }

    [Theory]
    [InlineData("[]", "")]
    [InlineData("{\"Billing\":1}", "/Billing")]
    [InlineData("{\"Billing\":{\"entityTypes\":[]}}", "/Billing/entityTypes")]
    [InlineData("{\"Billing\":{\"entityTypes\":{\"X\":1}}}", "/Billing/entityTypes/X")]
    [InlineData("{\"Billing\":{\"commonTypes\":{\"X\":[]}}}", "/Billing/commonTypes/X")]
    [InlineData("{\"Billing\":{\"actions\":{\"X\":\"a\"}}}", "/Billing/actions/X")]
    public void SchemaLayoutProblemsAreReported(string schema, string path)
    {
        var diagnostic = Run(Source("a", schema)).Single(MergeCodes.InvalidLayout);

        diagnostic.Path.Should().Be(path);
        diagnostic.Sources.Should().Equal("a");
    }

    [Theory]
    [InlineData("{\"formatVersion\":1,\"namespace\":\"B\"}", "/externalTypes")]
    [InlineData("{\"formatVersion\":1,\"namespace\":\"B\",\"externalTypes\":{}}", "/externalTypes")]
    [InlineData("{\"formatVersion\":1,\"externalTypes\":[]}", "/namespace")]
    [InlineData("{\"formatVersion\":1,\"namespace\":\"B\",\"externalTypes\":[1]}", "/externalTypes/0")]
    [InlineData("{\"formatVersion\":1,\"namespace\":\"B\",\"externalTypes\":[{}]}", "/externalTypes/0/name")]
    [InlineData("{\"formatVersion\":1,\"namespace\":\"B\",\"externalTypes\":[{\"name\":\"A::B\",\"attributes\":[]}]}", "/externalTypes/0/attributes")]
    [InlineData("{\"formatVersion\":1,\"namespace\":\"B\",\"externalTypes\":[{\"name\":\"A::B\",\"attributes\":{\"X\":1}}]}", "/externalTypes/0/attributes/X")]
    [InlineData("[]", "")]
    public void ExternalsLayoutProblemsAreReported(string externals, string path)
    {
        var diagnostic = Run(new FragmentSource("a", EmptySchema, externals)).Single(MergeCodes.InvalidLayout);

        diagnostic.Path.Should().Be(path);
    }

    [Theory]
    [InlineData("{\"formatVersion\":1,\"namespace\":\"B\"}", "/policies")]
    [InlineData("{\"formatVersion\":1,\"namespace\":\"B\",\"policies\":[1]}", "/policies/0")]
    [InlineData("{\"formatVersion\":1,\"namespace\":\"B\",\"policies\":[{\"name\":\"p\",\"kind\":\"static\"}]}", "/policies/0/statement")]
    [InlineData("{\"formatVersion\":1,\"namespace\":\"B\",\"policies\":[{\"name\":\"p\",\"kind\":\"static\",\"statement\":\"s\",\"description\":1}]}", "/policies/0/description")]
    public void PolicyLayoutProblemsAreReported(string policies, string path)
    {
        var diagnostic = Run(new FragmentSource("a", EmptySchema, Externals("B", "a"), policies)).Single(MergeCodes.InvalidLayout);

        diagnostic.Path.Should().Be(path);
    }

    [Fact]
    public void AFileWithABadFormatVersionHasNoFurtherLayoutCheck()
    {
        var externals = "{\"formatVersion\":2}";

        Run(new FragmentSource("a", EmptySchema, externals)).Diagnostics.Select(d => d.Code).Should().Equal(MergeCodes.UnsupportedFormatVersion);
    }

    [Fact]
    public void DuplicateSourceNamesAreRejected()
    {
        var act = () => Run(Source("a", EmptySchema), Source("a", EmptySchema));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void NullArgumentsAreRejected()
    {
        var nullSources = () => CedarMerger.Merge(null!);
        nullSources.Should().Throw<ArgumentNullException>();
        var nullName = () => new FragmentSource(null!, "{}", "{}");
        nullName.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void NoSourcesGiveAnEmptySchema()
    {
        var result = CedarMerger.Merge(Array.Empty<FragmentSource>());

        result.ShouldSucceed();
        result.SchemaJson.Should().Be("{}");
        result.PolicyStatements().Should().BeEmpty();
    }
}

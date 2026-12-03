using System.Text.Json;
using System.Text.Json.Nodes;
using static Oproto.Cedar.Merge.UnitTests.Frag;

namespace Oproto.Cedar.Merge.UnitTests;

public class ReportTests
{
    [Fact]
    public void CountsDescribeTheMergedResult()
    {
        var result = CedarMerger.Merge(Fixture.Load());

        result.Report.Counts.Should().Be(new MergeReportCounts(2, 2, 4, 3, 3, 5, 1, 1535, 0, 0));
        result.Report.Succeeded.Should().BeTrue();
        result.Report.Sources.Select(s => s.Name).Should().Equal("billing", "identity");
    }

    [Fact]
    public void FailedMergeHasZeroItemCountsAndNoOutputs()
    {
        var result = Run(Source("a", "nope"), Source("b", Schema(Ns("Billing", Entity("X")))));

        result.Report.Succeeded.Should().BeFalse();
        result.Report.Counts.Should().Be(new MergeReportCounts(2, 0, 0, 0, 0, 0, 0, 0, 1, 0));
        result.ShouldHaveNoOutputs();
    }

    [Fact]
    public void ProfileFailureKeepsTheComputedCountsButNoOutputs()
    {
        var policies = Policies("Billing", "a", Policy("p", "static", new string('x', 10001)));

        var result = Run(Source("a", Schema(Ns("Billing", Entity("X"))), policies));

        result.Report.Counts.EntityTypes.Should().Be(1);
        result.Report.Counts.Policies.Should().Be(1);
        result.Report.Counts.Errors.Should().Be(1);
        result.ShouldHaveNoOutputs();
    }

    [Fact]
    public void DiagnosticsAreSortedByCodePathSourcesAndMessage()
    {
        var invoice = Entity("Invoice", memberOf: Names("Z::One", "A::Two"));
        var result = Run(Source("b", Schema(Ns("Billing", invoice))), Source("a", Schema(Ns("Billing", Entity("Other", memberOf: Names("Q::Three"))))));

        result.Diagnostics.Select(d => d.Path).Should().Equal(
            "/Billing/entityTypes/Invoice/memberOfTypes/0",
            "/Billing/entityTypes/Invoice/memberOfTypes/1",
            "/Billing/entityTypes/Other/memberOfTypes/0");
    }

    [Fact]
    public void WarningsSortAfterErrorsOfLowerCodes()
    {
        var a = Source("a", Schema(Ns("Billing", Entity("Invoice", memberOf: Names("Z::One")))), externals: Externals("Billing", "x"), assemblyName: "y");

        var result = Run(a);

        result.Diagnostics.Select(d => d.Code).Should().Equal(MergeCodes.UnresolvedReference, MergeCodes.AssemblyMismatch);
    }

    [Fact]
    public void ReportJsonHasTheDocumentedMembersInOrder()
    {
        var result = Run(new FragmentSource("a", Schema(Ns("Billing", Entity("X", memberOf: Names("Q::T")))), Externals("Billing", "a"), null, "a")
        {
            SchemaFile = "a/a.cedarschema.json",
            ExternalsFile = "a/a.cedarexternals.json",
        });

        var json = result.Report.ToJson();

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        root.EnumerateObject().Select(p => p.Name).Should().Equal("formatVersion", "profile", "succeeded", "sources", "counts", "diagnostics");
        root.GetProperty("counts").EnumerateObject().Select(p => p.Name).Should().Equal(
            "sources", "namespaces", "entityTypes", "commonTypes", "actions", "policies", "templates", "schemaBytes", "errors", "warnings");
        var source = root.GetProperty("sources")[0];
        source.EnumerateObject().Select(p => p.Name).Should().Equal("name", "assembly", "schemaFile", "externalsFile", "policiesFile");
        source.GetProperty("policiesFile").ValueKind.Should().Be(JsonValueKind.Null);
        var diagnostic = root.GetProperty("diagnostics")[0];
        diagnostic.EnumerateObject().Select(p => p.Name).Should().Equal("code", "severity", "message", "sources", "path");
        diagnostic.GetProperty("severity").GetString().Should().Be("error");
        json.Should().NotEndWith("\n");
    }

    [Fact]
    public void ReportHoldsNoTimestampVersionOrAbsolutePath()
    {
        var json = CedarMerger.Merge(Fixture.Load()).Report.ToJson();

        json.Should().NotContain(AppContext.BaseDirectory);
        json.Should().NotContainAny("timestamp", "\"version\"", "generated");
    }

    [Fact]
    public void PutSchemaRoundTripsThroughJsonDocument()
    {
        var result = CedarMerger.Merge(Fixture.Load());

        using var wrapper = JsonDocument.Parse(result.PutSchemaJson()!);
        wrapper.RootElement.EnumerateObject().Select(p => p.Name).Should().Equal("cedarJson");
        var inner = wrapper.RootElement.GetProperty("cedarJson").GetString()!;
        inner.Should().NotContainAny("\n", ": ", " {");
        System.Text.Encoding.UTF8.GetByteCount(inner).Should().Be(result.Report.Counts.SchemaBytes);
        JsonNode.DeepEquals(JsonNode.Parse(inner), JsonNode.Parse(result.SchemaJson!)).Should().BeTrue();
    }

    [Fact]
    public void PutSchemaIsNullWhenTheMergeFailed()
    {
        Run(Source("a", "nope")).PutSchemaJson().Should().BeNull();
    }

    [Fact]
    public void WithDiagnosticsAddingAWarningKeepsTheResult()
    {
        var result = CedarMerger.Merge(Fixture.Load());
        var warning = new MergeDiagnostic("CUSTOM", MergeSeverity.Warning, "careful", new[] { "billing" });

        var changed = result.WithDiagnostics(new[] { warning });

        changed.Succeeded.Should().BeTrue();
        changed.SchemaJson.Should().Be(result.SchemaJson);
        changed.PutSchemaJson().Should().Be(result.PutSchemaJson());
        changed.Diagnostics.Should().ContainSingle().Which.Should().Be(warning);
        changed.Report.Counts.Warnings.Should().Be(1);
    }

    [Fact]
    public void WithDiagnosticsAddingAnErrorFailsTheResultAndDropsTheOutputs()
    {
        var result = CedarMerger.Merge(Fixture.Load());
        var error = new MergeDiagnostic(MergeCodes.CedarValidation, MergeSeverity.Error, "cedar said no", Array.Empty<string>());

        var changed = result.WithDiagnostics(new[] { error });

        changed.Succeeded.Should().BeFalse();
        changed.ShouldHaveNoOutputs();
        changed.Report.Succeeded.Should().BeFalse();
        changed.Report.Counts.Errors.Should().Be(1);
        changed.Report.Counts.EntityTypes.Should().Be(4);
        changed.Report.ToJson().Should().Contain("\"succeeded\": false").And.Contain("CEDARM040");
    }

    [Fact]
    public void WithDiagnosticsLeavesTheOriginalResultUnchanged()
    {
        var result = CedarMerger.Merge(Fixture.Load());

        result.WithDiagnostics(new[] { new MergeDiagnostic("X", MergeSeverity.Error, "m", Array.Empty<string>()) });

        result.Succeeded.Should().BeTrue();
        result.SchemaJson.Should().NotBeNull();
        result.Diagnostics.Should().BeEmpty();
    }

    [Fact]
    public void WithDiagnosticsOnAFailedResultStaysFailedAndKeepsOrder()
    {
        var failed = Run(Source("a", "nope"));
        var extra = new MergeDiagnostic("AAA", MergeSeverity.Warning, "w", Array.Empty<string>());

        var changed = failed.WithDiagnostics(new[] { extra });

        changed.Succeeded.Should().BeFalse();
        changed.Diagnostics.Select(d => d.Code).Should().Equal("AAA", MergeCodes.InvalidJson);
    }

    [Fact]
    public void WithDiagnosticsRejectsNull()
    {
        var act = () => CedarMerger.Merge(Fixture.Load()).WithDiagnostics(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ReportIsAvailableForFailedMerges()
    {
        var report = Run(Source("a", "nope")).Report;

        report.Succeeded.Should().BeFalse();
        report.Diagnostics.Should().ContainSingle();
        report.ToJson().Should().Contain("\"succeeded\": false");
    }
}

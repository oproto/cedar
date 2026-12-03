using static Oproto.Cedar.Merge.UnitTests.Frag;

namespace Oproto.Cedar.Merge.UnitTests;

public class ConflictTests
{
    [Fact]
    public void DifferentEntityTypeNamesBothSourcesAndThePath()
    {
        var a = Source("alpha", Schema(Ns("Billing", Entity("Invoice", attributes: Attr("Number", Str)))));
        var b = Source("beta", Schema(Ns("Billing", Entity("Invoice", attributes: Attr("Number", "{\"type\":\"Long\"}")))));

        var result = Run(b, a);

        var diagnostic = result.Single(MergeCodes.SchemaConflict);
        diagnostic.Severity.Should().Be(MergeSeverity.Error);
        diagnostic.Sources.Should().Equal("alpha", "beta");
        diagnostic.Path.Should().Be("/Billing/entityTypes/Invoice");
        diagnostic.Message.Should().Contain("entity type 'Invoice'").And.Contain("'alpha'").And.Contain("'beta'");
        result.ShouldHaveNoOutputs();
    }

    [Fact]
    public void DifferentCommonTypeIsAConflict()
    {
        var a = Source("a", Schema(Ns("Billing", commons: Common("Ctx", Attr("X", Str)))));
        var b = Source("b", Schema(Ns("Billing", commons: Common("Ctx", Attr("X", "{\"type\":\"Long\"}")))));

        var diagnostic = Run(a, b).Single(MergeCodes.SchemaConflict);

        diagnostic.Path.Should().Be("/Billing/commonTypes/Ctx");
        diagnostic.Sources.Should().Equal("a", "b");
    }

    [Fact]
    public void DifferentActionIsAConflict()
    {
        var entities = Entity("User") + "," + Entity("Invoice") + "," + Entity("Other");
        var a = Source("a", Schema(Ns("Billing", entities, actions: Act("read", Names("Billing::User"), Names("Billing::Invoice")))));
        var b = Source("b", Schema(Ns("Billing", entities, actions: Act("read", Names("Billing::User"), Names("Billing::Other")))));

        var diagnostic = Run(a, b).Single(MergeCodes.SchemaConflict);

        diagnostic.Path.Should().Be("/Billing/actions/read");
        diagnostic.Message.Should().Contain("action 'read'");
    }

    [Fact]
    public void PathEscapesSlashAndTilde()
    {
        var a = Source("a", Schema(Ns("Billing", actions: Act("a/b~c", string.Empty, string.Empty))));
        var b = Source("b", Schema(Ns("Billing", Entity("X"), actions: Act("a/b~c", string.Empty, Names("Billing::X")))));

        var diagnostic = Run(a, b).Single(MergeCodes.SchemaConflict);

        diagnostic.Path.Should().Be("/Billing/actions/a~1b~0c");
    }

    [Fact]
    public void AllConflictsOfTheStageAreReported()
    {
        var a = Source("a", Schema(Ns("Billing", Entity("One", attributes: Attr("X", Str)) + "," + Entity("Two", attributes: Attr("X", Str)))));
        var b = Source("b", Schema(Ns("Billing", Entity("One", attributes: Attr("Y", Str)) + "," + Entity("Two", attributes: Attr("Y", Str)))));

        var result = Run(a, b);

        result.Diagnostics.Where(d => d.Code == MergeCodes.SchemaConflict).Select(d => d.Path)
            .Should().Equal("/Billing/entityTypes/One", "/Billing/entityTypes/Two");
    }

    [Fact]
    public void ConflictedItemKeepsTheFirstDefinitionAndLaterStagesDoNotRun()
    {
        // The unresolved reference of "b" would be CEDARM022, but the conflict stops the merge first.
        var a = Source("a", Schema(Ns("Billing", Entity("Invoice", attributes: Attr("X", Str)))));
        var b = Source("b", Schema(Ns("Billing", Entity("Invoice", memberOf: Names("Billing::Missing")))));

        var result = Run(a, b);

        result.Diagnostics.Select(d => d.Code).Should().Equal(MergeCodes.SchemaConflict);
    }
}

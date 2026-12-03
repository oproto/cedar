using static Oproto.Cedar.Merge.UnitTests.Frag;

namespace Oproto.Cedar.Merge.UnitTests;

public class DedupeTests
{
    private static readonly string Invoice = Entity("Invoice", attributes: Attr("Number", Str) + "," + Attr("Total", Str));

    [Fact]
    public void IdenticalEntityTypeInTwoSourcesIsMergedOnce()
    {
        var a = Source("a", Schema(Ns("Billing", Invoice)));
        var b = Source("b", Schema(Ns("Billing", Invoice)));

        var result = Run(a, b);

        result.ShouldSucceed();
        result.Diagnostics.Should().BeEmpty();
        result.Report.Counts.EntityTypes.Should().Be(1);
    }

    [Fact]
    public void IdenticalDefinitionWithDifferentKeyOrderIsNotAConflict()
    {
        var a = Source("a", Schema(Ns("Billing", "\"Invoice\":{\"shape\":{\"type\":\"Record\",\"attributes\":{\"Number\":{\"type\":\"String\"},\"Total\":{\"type\":\"String\"}}}}")));
        var b = Source("b", Schema(Ns("Billing", "\"Invoice\":{\"shape\":{\"attributes\":{\"Total\":{\"type\":\"String\"},\"Number\":{\"type\":\"String\"}},\"type\":\"Record\"}}")));

        var result = Run(a, b);

        result.ShouldSucceed();
        result.SchemaJson!.Should().Contain("\"Invoice\"");
    }

    [Fact]
    public void ArraysAreComparedInOrder()
    {
        var a = Source("a", Schema(Ns("Billing", Entity("Invoice", memberOf: Names("Billing::A", "Billing::B")) + "," + Entity("A") + "," + Entity("B"))));
        var b = Source("b", Schema(Ns("Billing", Entity("Invoice", memberOf: Names("Billing::B", "Billing::A")) + "," + Entity("A") + "," + Entity("B"))));

        var result = Run(a, b);

        var diagnostic = result.Single(MergeCodes.SchemaConflict);
        diagnostic.Path.Should().Be("/Billing/entityTypes/Invoice");
    }

    [Fact]
    public void NamespaceIsMergedAcrossSources()
    {
        var a = Source("a", Schema(Ns("Shared", Entity("One"))));
        var b = Source("b", Schema(Ns("Shared", Entity("Two"))));

        var result = Run(a, b);

        result.ShouldSucceed();
        result.Report.Counts.Namespaces.Should().Be(1);
        result.Report.Counts.EntityTypes.Should().Be(2);
        result.SchemaJson!.Should().Contain("\"One\"").And.Contain("\"Two\"");
    }

    [Fact]
    public void NamesAreNotNormalised()
    {
        // "Tenant" and "Billing::Tenant" in a reference are different texts, so two definitions that use each differ.
        var a = Source("a", Schema(Ns("Billing", Entity("Invoice", memberOf: Names("Tenant")) + "," + Entity("Tenant"))));
        var b = Source("b", Schema(Ns("Billing", Entity("Invoice", memberOf: Names("Billing::Tenant")) + "," + Entity("Tenant"))));

        Run(a, b).Single(MergeCodes.SchemaConflict);
    }

    [Fact]
    public void IdenticalActionsAndCommonTypesAreMerged()
    {
        var common = Common("Ctx", Attr("Mfa", "{\"type\":\"Boolean\"}"));
        var action = Act("read", Names("Billing::User"), Names("Billing::Invoice"), "Billing::Ctx");
        var entities = Entity("User") + "," + Entity("Invoice");
        var a = Source("a", Schema(Ns("Billing", entities, common, action)));
        var b = Source("b", Schema(Ns("Billing", entities, common, action)));

        var result = Run(a, b);

        result.ShouldSucceed();
        result.Report.Counts.CommonTypes.Should().Be(1);
        result.Report.Counts.Actions.Should().Be(1);
    }
}

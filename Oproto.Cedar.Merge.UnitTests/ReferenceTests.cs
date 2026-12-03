using static Oproto.Cedar.Merge.UnitTests.Frag;

namespace Oproto.Cedar.Merge.UnitTests;

public class ReferenceTests
{
    [Fact]
    public void UnresolvedMemberOfTypesNamesTheContainingSource()
    {
        var source = Source("billing", Schema(Ns("Billing", Entity("Invoice", memberOf: Names("Identity::Tenant")))));

        var diagnostic = Run(source).Single(MergeCodes.UnresolvedReference);

        diagnostic.Sources.Should().Equal("billing");
        diagnostic.Path.Should().Be("/Billing/entityTypes/Invoice/memberOfTypes/0");
        diagnostic.Message.Should().Contain("Identity::Tenant");
    }

    [Fact]
    public void ResolvedMemberOfTypesAcrossSourcesPasses()
    {
        var billing = Source("billing", Schema(Ns("Billing", Entity("Invoice", memberOf: Names("Identity::Tenant")))));
        var identity = Source("identity", Schema(Ns("Identity", Entity("Tenant"))));

        Run(billing, identity).ShouldSucceed();
    }

    [Fact]
    public void UnresolvedEntityValuedAttributeIsReported()
    {
        var attribute = Attr("Owner", "{\"type\":\"Entity\",\"name\":\"Identity::User\"}");
        var source = Source("billing", Schema(Ns("Billing", Entity("Invoice", attributes: attribute))));

        var diagnostic = Run(source).Single(MergeCodes.UnresolvedReference);

        diagnostic.Path.Should().Be("/Billing/entityTypes/Invoice/shape/attributes/Owner/name");
    }

    [Fact]
    public void EntityValuedAttributeMustNotNameACommonType()
    {
        var attribute = Attr("Owner", "{\"type\":\"Entity\",\"name\":\"Billing::Address\"}");
        var source = Source("billing", Schema(Ns("Billing", Entity("Invoice", attributes: attribute), Common("Address", Attr("City", Str)))));

        Run(source).Single(MergeCodes.UnresolvedReference);
    }

    [Fact]
    public void EntityOrCommonAcceptsBoth()
    {
        var attributes = Attr("Owner", "{\"type\":\"EntityOrCommon\",\"name\":\"Billing::Other\"}") + "," +
            Attr("Address", "{\"type\":\"EntityOrCommon\",\"name\":\"Billing::Address\"}");
        var source = Source("billing", Schema(Ns("Billing", Entity("Invoice", attributes: attributes) + "," + Entity("Other"), Common("Address", Attr("City", Str)))));

        Run(source).ShouldSucceed();
    }

    [Fact]
    public void UnresolvedBareCommonTypeIsReported()
    {
        var attribute = Attr("BillTo", "{\"type\":\"Billing::BillingAddress\"}");
        var source = Source("billing", Schema(Ns("Billing", Entity("Invoice", attributes: attribute))));

        var diagnostic = Run(source).Single(MergeCodes.UnresolvedReference);

        diagnostic.Path.Should().Be("/Billing/entityTypes/Invoice/shape/attributes/BillTo/type");
    }

    [Fact]
    public void BareCommonTypeResolvesToACommonTypeOfAnotherSource()
    {
        var attribute = Attr("BillTo", "{\"type\":\"Shared::Address\"}");
        var billing = Source("billing", Schema(Ns("Billing", Entity("Invoice", attributes: attribute))));
        var shared = Source("shared", Schema(Ns("Shared", commons: Common("Address", Attr("City", Str)))));

        Run(billing, shared).ShouldSucceed();
    }

    [Fact]
    public void ReferencesInsideSetsRecordsAndCommonTypesAreWalked()
    {
        var nested = Attr("Tags", "{\"type\":\"Set\",\"element\":{\"type\":\"Record\",\"attributes\":{\"Inner\":{\"type\":\"Nowhere::Thing\"}}}}");
        var source = Source("billing", Schema(Ns("Billing", Entity("Invoice", attributes: nested), Common("Ctx", Attr("X", "{\"type\":\"Nowhere::Other\"}")))));

        var result = Run(source);

        result.Diagnostics.Where(d => d.Code == MergeCodes.UnresolvedReference).Select(d => d.Path).Should().Equal(
            "/Billing/commonTypes/Ctx/attributes/X/type",
            "/Billing/entityTypes/Invoice/shape/attributes/Tags/element/attributes/Inner/type");
    }

    [Fact]
    public void TagsAreWalked()
    {
        var entity = "\"Invoice\":{\"tags\":{\"type\":\"Nowhere::Thing\"}}";
        var source = Source("billing", Schema(Ns("Billing", entity)));

        Run(source).Single(MergeCodes.UnresolvedReference).Path.Should().Be("/Billing/entityTypes/Invoice/tags/type");
    }

    [Fact]
    public void UnresolvedAppliesToPrincipalIsReported()
    {
        var source = Source("billing", Schema(Ns("Billing", Entity("Invoice"), actions: Act("read", Names("Identity::User"), Names("Billing::Invoice")))));

        var diagnostic = Run(source).Single(MergeCodes.UnresolvedReference);

        diagnostic.Path.Should().Be("/Billing/actions/read/appliesTo/principalTypes/0");
        diagnostic.Sources.Should().Equal("billing");
    }

    [Fact]
    public void UnresolvedAppliesToResourceIsReported()
    {
        var source = Source("billing", Schema(Ns("Billing", Entity("User"), actions: Act("read", Names("Billing::User"), Names("Billing::Invoice")))));

        Run(source).Single(MergeCodes.UnresolvedReference).Path.Should().Be("/Billing/actions/read/appliesTo/resourceTypes/0");
    }

    [Fact]
    public void UnresolvedAppliesToContextIsReported()
    {
        var entities = Entity("User") + "," + Entity("Invoice");
        var source = Source("billing", Schema(Ns("Billing", entities, actions: Act("read", Names("Billing::User"), Names("Billing::Invoice"), "Billing::Ctx"))));

        var diagnostic = Run(source).Single(MergeCodes.UnresolvedReference);

        diagnostic.Path.Should().Be("/Billing/actions/read/appliesTo/context/type");
    }

    [Fact]
    public void ContextResolvesToACommonTypeOfAnotherSource()
    {
        var entities = Entity("User") + "," + Entity("Invoice");
        var billing = Source("billing", Schema(Ns("Billing", entities, actions: Act("read", Names("Billing::User"), Names("Billing::Invoice"), "Contexts::Ctx"))));
        var contexts = Source("contexts", Schema(Ns("Contexts", commons: Common("Ctx", Attr("X", Str)))));

        Run(billing, contexts).ShouldSucceed();
    }

    [Fact]
    public void UnqualifiedNamesResolveInTheContainingNamespace()
    {
        var source = Source("billing", Schema(Ns("Billing", Entity("Invoice", memberOf: Names("Tenant")) + "," + Entity("Tenant"))));

        Run(source).ShouldSucceed();
    }

    [Fact]
    public void UnqualifiedNamesDoNotFallBackToAnotherNamespace()
    {
        var billing = Source("billing", Schema(Ns("Billing", Entity("Invoice", memberOf: Names("Tenant")))));
        var identity = Source("identity", Schema(Ns("Identity", Entity("Tenant"))));

        Run(billing, identity).Single(MergeCodes.UnresolvedReference).Message.Should().Contain("'Billing::Tenant'");
    }

    [Fact]
    public void UnresolvedReferenceNamesEveryOwnerOfTheContainingItem()
    {
        var invoice = Entity("Invoice", memberOf: Names("Identity::Tenant"));
        var a = Source("a", Schema(Ns("Billing", invoice)));
        var b = Source("b", Schema(Ns("Billing", invoice)));

        Run(a, b).Single(MergeCodes.UnresolvedReference).Sources.Should().Equal("a", "b");
    }

    [Fact]
    public void NamespaceNamesWithSeparatorsSplitAtTheLastSeparator()
    {
        var billing = Source("billing", Schema(Ns("Org::Billing", Entity("Invoice", memberOf: Names("Org::Identity::Tenant")))));
        var identity = Source("identity", Schema(Ns("Org::Identity", Entity("Tenant"))));

        Run(billing, identity).ShouldSucceed();
    }

    [Fact]
    public void ReferenceErrorsStopTheStubCheck()
    {
        var consumer = Source("billing", Schema(Ns("Billing", Entity("Invoice", memberOf: Names("Missing::Thing")))), externals: Externals("Billing", "billing", Stub("Identity::Tenant")));

        Run(consumer).Diagnostics.Select(d => d.Code).Should().Equal(MergeCodes.UnresolvedReference);
    }
    [Theory]
    [InlineData("decimal")]
    [InlineData("ipaddr")]
    [InlineData("datetime")]
    [InlineData("duration")]
    [InlineData("String")]
    [InlineData("Long")]
    [InlineData("Boolean")]
    [InlineData("__cedar::decimal")]
    [InlineData("__cedar::ipaddr")]
    [InlineData("__cedar::datetime")]
    [InlineData("__cedar::duration")]
    [InlineData("__cedar::String")]
    [InlineData("__cedar::Long")]
    [InlineData("__cedar::Boolean")]
    public void BuiltInTypeNamesAreNotReferences(string name)
    {
        var attribute = Attr("Value", "{\"type\":\"" + name + "\"}");
        var source = Source("billing", Schema(Ns("Billing", Entity("Invoice", attributes: attribute))));
        Run(source).ShouldSucceed();
    }

    [Fact]
    public void AnUnknownBareNameIsStillUnresolved()
    {
        var attribute = Attr("Value", "{\"type\":\"money\"}");
        var source = Source("billing", Schema(Ns("Billing", Entity("Invoice", attributes: attribute))));
        Run(source).Single(MergeCodes.UnresolvedReference).Path.Should().Be("/Billing/entityTypes/Invoice/shape/attributes/Value/type");
    }
}

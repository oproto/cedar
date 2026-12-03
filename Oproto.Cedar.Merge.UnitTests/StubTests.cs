using static Oproto.Cedar.Merge.UnitTests.Frag;

namespace Oproto.Cedar.Merge.UnitTests;

public class StubTests
{
    private const string Optional = "{\"type\":\"String\",\"required\":false}";
    private const string LongType = "{\"type\":\"Long\"}";

    private static FragmentSource Owner(string attributes = "") =>
        Source("identity", Schema(Ns("Identity", Entity("Tenant", attributes: attributes))));

    private static FragmentSource Consumer(string stubAttributes, string? name = "Identity::Tenant") =>
        Source("billing", Schema(Ns("Billing", Entity("Invoice", memberOf: Names("Identity::Tenant")))), externals: Externals("Billing", "billing", Stub(name!, stubAttributes.Length == 0 ? null : stubAttributes)));

    [Fact]
    public void UnresolvedStubNamesTheTypeAndThePathOfTheExpectedDefinition()
    {
        var consumer = Source("billing", Schema(Ns("Billing")), externals: Externals("Billing", "billing", Stub("Identity::Tenant")));

        var diagnostic = Run(consumer).Single(MergeCodes.UnresolvedStub);

        diagnostic.Sources.Should().Equal("billing");
        diagnostic.Path.Should().Be("/Identity/entityTypes/Tenant");
        diagnostic.Message.Should().Contain("Identity::Tenant");
    }

    [Fact]
    public void StubWithoutAttributesPassesWhenTheOwnerDefinesTheType()
    {
        var result = Run(Owner(Attr("Plan", Str)), Consumer(string.Empty));

        result.ShouldSucceed();
    }

    [Fact]
    public void StubThatDeclaresASubsetOfTheAttributesPasses()
    {
        var owner = Owner(Attr("Plan", Str) + "," + Attr("Region", Optional));

        var result = Run(owner, Consumer(Attr("Plan", Str)));

        result.ShouldSucceed();
    }

    [Fact]
    public void StubWithMatchingTypeAndRequiredFlagPasses()
    {
        var owner = Owner(Attr("Plan", Str) + "," + Attr("Region", Optional));

        var result = Run(owner, Consumer(Attr("Plan", Str) + "," + Attr("Region", Optional)));

        result.ShouldSucceed();
    }

    [Fact]
    public void MissingAttributeIsReportedWithTheStubAndTheOwner()
    {
        var diagnostic = Run(Owner(Attr("Plan", Str)), Consumer(Attr("Tier", Str))).Single(MergeCodes.StubAttributeMismatch);

        diagnostic.Sources.Should().Equal("billing", "identity");
        diagnostic.Path.Should().Be("/Identity/entityTypes/Tenant/shape/attributes/Tier");
        diagnostic.Message.Should().Contain("missing").And.Contain("'Tier'");
    }

    [Fact]
    public void DifferentTypeIsReported()
    {
        var diagnostic = Run(Owner(Attr("Plan", Str)), Consumer(Attr("Plan", LongType))).Single(MergeCodes.StubAttributeMismatch);

        diagnostic.Path.Should().Be("/Identity/entityTypes/Tenant/shape/attributes/Plan");
        diagnostic.Message.Should().Contain("type differs");
    }

    [Fact]
    public void DifferentRequiredFlagIsReported()
    {
        var diagnostic = Run(Owner(Attr("Plan", Str)), Consumer(Attr("Plan", Optional))).Single(MergeCodes.StubAttributeMismatch);

        diagnostic.Message.Should().Contain("required flag differs");
    }

    [Fact]
    public void RequiredTrueAndAbsentAreEqual()
    {
        var owner = Owner(Attr("Plan", "{\"type\":\"String\",\"required\":true}"));

        Run(owner, Consumer(Attr("Plan", Str))).ShouldSucceed();
    }

    [Fact]
    public void OwnerWithoutInlineRecordShapeCountsAsAttributeMissing()
    {
        var owner = Source("identity", Schema(Ns("Identity", "\"Tenant\":{}")));

        var diagnostic = Run(owner, Consumer(Attr("Plan", Str))).Single(MergeCodes.StubAttributeMismatch);

        diagnostic.Message.Should().Contain("missing");
    }

    [Fact]
    public void StubNeverConflictsWithTheOwnerAndTwoStubsMayDeclareDifferentSubsets()
    {
        var owner = Owner(Attr("Plan", Str) + "," + Attr("Region", Optional));
        var one = Source("one", Schema(Ns("One")), externals: Externals("One", "one", Stub("Identity::Tenant", Attr("Plan", Str))));
        var two = Source("two", Schema(Ns("Two")), externals: Externals("Two", "two", Stub("Identity::Tenant", Attr("Region", Optional))));

        Run(owner, one, two).ShouldSucceed();
    }

    [Fact]
    public void StubOfAnUnqualifiedNameIsUnresolved()
    {
        var consumer = Source("billing", Schema(Ns("Billing")), externals: Externals("Billing", "billing", Stub("Tenant")));

        Run(consumer).Single(MergeCodes.UnresolvedStub).Path.Should().Be("//entityTypes/Tenant");
    }
}

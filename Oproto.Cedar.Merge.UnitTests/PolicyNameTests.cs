using static Oproto.Cedar.Merge.UnitTests.Frag;
namespace Oproto.Cedar.Merge.UnitTests;
public class PolicyNameTests
{
    private const string Statement = "permit (principal, action, resource);";
    private const string TemplateStatement = "permit (principal == ?principal, action, resource);";
    private static MergeResult RunWith(string name, string kind = "static", ProfileLimits? limits = null)
    {
        var statement = kind == "template" ? TemplateStatement : Statement;
        var source = Source("a", Schema(Ns("Billing")), Policies("Billing", "a", Policy(name, kind, statement)));
        return limits == null ? Run(source) : Run(TargetProfiles.VerifiedPermissions(limits), source);
    }
    [Fact]
    public void DefaultLimitIs145()
    {
        ProfileLimits.Default.MaxPolicyNameLength.Should().Be(145);
    }
    [Fact]
    public void CodeIsCedarM035()
    {
        MergeCodes.InvalidPolicyName.Should().Be("CEDARM035");
    }
    [Theory]
    [InlineData("static")]
    [InlineData("template")]
    public void NameOfExactlyTheLimitPassesAndOneMoreFails(string kind)
    {
        RunWith(new string('a', 145), kind).ShouldSucceed();
        var result = RunWith(new string('a', 146), kind);
        var diagnostic = result.Single(MergeCodes.InvalidPolicyName);
        diagnostic.Message.Should().Contain("146").And.Contain("145").And.Contain(kind);
        result.ShouldHaveNoOutputs();
    }
    [Theory]
    [InlineData("abcdefghijklmnopqrstuvwxyz")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXYZ")]
    [InlineData("0123456789")]
    [InlineData("a-b")]
    [InlineData("a_b")]
    [InlineData("a/b")]
    [InlineData("finance-can-read-invoices")]
    [InlineData("team/Billing_2-v1")]
    [InlineData("/")]
    public void EveryAllowedCharacterClassPasses(string name)
    {
        RunWith(name).ShouldSucceed();
        RunWith(name, "template").ShouldSucceed();
    }
    [Theory]
    [InlineData("a b", " ", "U+0020")]
    [InlineData("a.b", ".", "U+002E")]
    [InlineData("a:b", ":", "U+003A")]
    [InlineData("caf\u00e9", "\u00e9", "U+00E9")]
    [InlineData("a@b", "@", "U+0040")]
    [InlineData("a#b", "#", "U+0023")]
    public void CharacterOutsideThePatternFails(string name, string character, string codePoint)
    {
        var diagnostic = RunWith(name).Single(MergeCodes.InvalidPolicyName);
        diagnostic.Severity.Should().Be(MergeSeverity.Error);
        diagnostic.Message.Should().Contain("'" + character + "' (" + codePoint + ")").And.Contain(name);
        RunWith(name, "template").Single(MergeCodes.InvalidPolicyName);
    }
    [Fact]
    public void ReportEntryNamesThePolicyTheSourcesAndThePath()
    {
        var policy = Policy("bad name.v1", "static", Statement);
        var result = Run(
            Source("b", Schema(Ns("B")), Policies("B", "b", policy)),
            Source("a", Schema(Ns("A")), Policies("A", "a", policy)));
        var diagnostic = result.Single(MergeCodes.InvalidPolicyName);
        diagnostic.Message.Should().Contain("static policy 'bad name.v1'").And.Contain("' ' (U+0020)").And.Contain("'.' (U+002E)");
        diagnostic.Sources.Should().Equal("a", "b");
        diagnostic.Path.Should().Be("/policies/bad name.v1");
        result.Report.Succeeded.Should().BeFalse();
        result.Report.Counts.Errors.Should().Be(1);
    }
    [Fact]
    public void SlashInThePathIsEscaped()
    {
        RunWith("a/b" + " ").Single(MergeCodes.InvalidPolicyName).Path.Should().Be("/policies/a~1b ");
    }
    [Fact]
    public void RepeatedOffendingCharacterIsListedOnce()
    {
        var message = RunWith("a.b.c").Single(MergeCodes.InvalidPolicyName).Message;
        message.IndexOf("(U+002E)", StringComparison.Ordinal).Should().Be(message.LastIndexOf("(U+002E)", StringComparison.Ordinal));
    }
    [Fact]
    public void LongNameWithABadCharacterGetsOneEntryWithBothReasons()
    {
        var diagnostic = RunWith(new string('a', 150) + ".").Single(MergeCodes.InvalidPolicyName);
        diagnostic.Message.Should().Contain("151 characters").And.Contain("limit of 145").And.Contain("(U+002E)");
    }
    [Fact]
    public void LimitIsConfigurable()
    {
        RunWith(new string('a', 10), limits: new ProfileLimits { MaxPolicyNameLength = 10 }).ShouldSucceed();
        RunWith(new string('a', 11), limits: new ProfileLimits { MaxPolicyNameLength = 10 })
            .Single(MergeCodes.InvalidPolicyName).Message.Should().Contain("11").And.Contain("limit of 10");
        RunWith(new string('a', 200), limits: new ProfileLimits { MaxPolicyNameLength = 200 }).ShouldSucceed();
        RunWith("a", limits: new ProfileLimits { MaxPolicyNameLength = 0 }).Single(MergeCodes.InvalidPolicyName);
    }
    [Fact]
    public void PolicyOfTwoSourcesIsCheckedOnce()
    {
        var policy = Policy("bad.name", "static", Statement);
        var result = Run(
            Source("a", Schema(Ns("A")), Policies("A", "a", policy)),
            Source("b", Schema(Ns("B")), Policies("B", "b", policy)));
        result.Diagnostics.Count(d => d.Code == MergeCodes.InvalidPolicyName).Should().Be(1);
    }
    [Fact]
    public void ReportOrderIsByPathAndDoesNotDependOnSourceOrder()
    {
        var a = Source("a", Schema(Ns("A")), Policies("A", "a", Policy("z.z", "static", Statement), Policy("ok", "static", Statement), Policy("a.a", "template", TemplateStatement)));
        var b = Source("b", Schema(Ns("B")), Policies("B", "b", Policy("m:m", "static", Statement)));
        var forward = Run(a, b);
        var backward = Run(b, a);
        forward.Diagnostics.Select(d => d.Path).Should().Equal("/policies/a.a", "/policies/m:m", "/policies/z.z");
        backward.Diagnostics.Select(d => (d.Code, d.Path, d.Message)).Should().Equal(forward.Diagnostics.Select(d => (d.Code, d.Path, d.Message)));
    }
    [Fact]
    public void NameCheckDoesNotRunWhenAnEarlierStageFailed()
    {
        var a = Source("a", Schema(Ns("A")), Policies("A", "a", Policy("bad.name", "static", Statement)));
        var b = Source("b", Schema(Ns("B")), Policies("B", "b", Policy("bad.name", "static", "forbid (principal, action, resource);")));
        var result = Run(a, b);
        result.Diagnostics.Select(d => d.Code).Should().Equal(MergeCodes.PolicyConflict);
    }
    [Fact]
    public void ValidNameWithOtherProfileErrorsStillReportsTheOtherErrorsOnly()
    {
        var result = RunWith("good-name", "static", new ProfileLimits { MaxPolicyBytes = 1 });
        result.Diagnostics.Select(d => d.Code).Should().Equal(MergeCodes.PolicyTooLarge);
    }
}

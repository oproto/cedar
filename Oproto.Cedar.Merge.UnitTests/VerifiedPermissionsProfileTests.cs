using static Oproto.Cedar.Merge.UnitTests.Frag;

namespace Oproto.Cedar.Merge.UnitTests;

public class VerifiedPermissionsProfileTests
{
    private static string PaddedSchema(int padding) =>
        Schema(Ns("Billing", Entity("E", attributes: Attr(new string('p', padding), Str))));

    private static int SchemaBytesWithPadding(int padding) =>
        CedarMerger.Merge(new[] { Source("a", PaddedSchema(padding)) }, new MergeOptions { Profile = TargetProfiles.VerifiedPermissions(new ProfileLimits { MaxSchemaBytes = int.MaxValue }) })
            .Report.Counts.SchemaBytes;

    [Fact]
    public void DefaultLimitsAreTheDocumentedOnes()
    {
        ProfileLimits.Default.MaxSchemaBytes.Should().Be(100000);
        ProfileLimits.Default.MaxNamespaces.Should().Be(100);
        ProfileLimits.Default.MaxPolicyBytes.Should().Be(10000);
        ProfileLimits.Default.MaxTemplates.Should().Be(40);
        ProfileLimits.Default.MaxPolicyNameLength.Should().Be(145);
    }

    [Fact]
    public void SchemaOfExactlyTheLimitPassesAndOneByteMoreFails()
    {
        var padding = 100000 - SchemaBytesWithPadding(0);

        var atLimit = Run(Source("a", PaddedSchema(padding)));
        var overLimit = Run(Source("a", PaddedSchema(padding + 1)));

        atLimit.ShouldSucceed();
        atLimit.Report.Counts.SchemaBytes.Should().Be(100000);
        var diagnostic = overLimit.Single(MergeCodes.SchemaTooLarge);
        diagnostic.Message.Should().Contain("100001").And.Contain("100000");
        diagnostic.Sources.Should().Equal("a");
        overLimit.ShouldHaveNoOutputs();
    }

    [Fact]
    public void SchemaSizeIsTheCompactUtf8SizeNotThePrettySize()
    {
        var result = Run(Source("a", Schema(Ns("Billing", Entity("E", attributes: Attr("é", Str))))));

        var compact = "{\"Billing\":{\"actions\":{},\"entityTypes\":{\"E\":{\"shape\":{\"attributes\":{\"é\":{\"type\":\"String\"}},\"type\":\"Record\"}}}}}";
        result.Report.Counts.SchemaBytes.Should().Be(System.Text.Encoding.UTF8.GetByteCount(compact));
    }

    [Fact]
    public void LimitsAreConfigurable()
    {
        var profile = TargetProfiles.VerifiedPermissions(new ProfileLimits { MaxSchemaBytes = 10 });

        Run(profile, Source("a", PaddedSchema(0))).Single(MergeCodes.SchemaTooLarge);
    }

    [Fact]
    public void HundredNamespacesPassAndHundredAndOneFail()
    {
        string Many(int count) => Schema(Enumerable.Range(0, count).Select(i => Ns("N" + i)).ToArray());

        Run(Source("a", Many(100))).ShouldSucceed();
        var diagnostic = Run(Source("a", Many(101))).Single(MergeCodes.TooManyNamespaces);
        diagnostic.Message.Should().Contain("101").And.Contain("100");
    }

    [Fact]
    public void PolicyOfExactlyTheLimitPassesAndOneByteMoreFails()
    {
        var atLimit = Source("a", Schema(Ns("Billing")), Policies("Billing", "a", Policy("p", "static", new string('x', 10000))));
        var overLimit = Source("a", Schema(Ns("Billing")), Policies("Billing", "a", Policy("p", "static", new string('x', 10001))));

        Run(atLimit).ShouldSucceed();
        var diagnostic = Run(overLimit).Single(MergeCodes.PolicyTooLarge);
        diagnostic.Path.Should().Be("/policies/p");
        diagnostic.Sources.Should().Equal("a");
    }

    [Fact]
    public void PolicySizeCountsUtf8BytesNotCharacters()
    {
        var atLimit = Source("a", Schema(Ns("Billing")), Policies("Billing", "a", Policy("p", "static", new string('é', 5000))));
        var overLimit = Source("a", Schema(Ns("Billing")), Policies("Billing", "a", Policy("p", "static", new string('é', 5001))));

        Run(atLimit).ShouldSucceed();
        Run(overLimit).Single(MergeCodes.PolicyTooLarge);
    }

    [Fact]
    public void OnePolicyTooLargeDiagnosticPerPolicy()
    {
        var policies = Policies("Billing", "a", Policy("one", "static", new string('x', 10001)), Policy("two", "static", new string('y', 10002)));

        var result = Run(Source("a", Schema(Ns("Billing")), policies));

        result.Diagnostics.Where(d => d.Code == MergeCodes.PolicyTooLarge).Select(d => d.Path).Should().Equal("/policies/one", "/policies/two");
    }

    [Fact]
    public void FortyTemplatesPassAndFortyOneFail()
    {
        string Templates(int count) => Policies("Billing", "a", Enumerable.Range(0, count).Select(i => Policy("t" + i, "template", "permit (principal == ?principal, action, resource);")).ToArray());

        Run(Source("a", Schema(Ns("Billing")), Templates(40))).ShouldSucceed();
        var diagnostic = Run(Source("a", Schema(Ns("Billing")), Templates(41))).Single(MergeCodes.TooManyTemplates);
        diagnostic.Message.Should().Contain("41").And.Contain("40");
    }

    [Fact]
    public void StaticPoliciesAreNotCountedAsTemplates()
    {
        var policies = Policies("Billing", "a", Enumerable.Range(0, 60).Select(i => Policy("s" + i, "static", "permit (principal, action, resource);")).ToArray());

        Run(Source("a", Schema(Ns("Billing")), policies)).ShouldSucceed();
    }

    [Fact]
    public void TemplateSharedByTwoSourcesCountsOnce()
    {
        var policy = Policy("t", "template", "permit (principal == ?principal, action, resource);");
        var result = Run(
            Source("a", Schema(Ns("A")), Policies("A", "a", policy)),
            Source("b", Schema(Ns("B")), Policies("B", "b", policy)));

        result.Report.Counts.Templates.Should().Be(1);
    }

    [Fact]
    public void EmptySchemaKeyFails()
    {
        var result = Run(Source("a", Schema(Ns(string.Empty, Entity("E")))));

        var diagnostic = result.Single(MergeCodes.EmptyNamespace);
        diagnostic.Path.Should().Be("/");
        diagnostic.Sources.Should().Equal("a");
    }

    [Fact]
    public void EmptyNamespaceMemberOfTheExternalsFileFails()
    {
        var result = Run(Source("a", Schema(Ns("Billing")), externals: Externals(string.Empty, "a")));

        var diagnostic = result.Single(MergeCodes.EmptyNamespace);
        diagnostic.Path.Should().Be("/namespace");
        diagnostic.Message.Should().Contain("externals");
    }

    [Fact]
    public void EmptyNamespaceMemberOfThePolicyFileFails()
    {
        var result = Run(Source("a", Schema(Ns("Billing")), Policies(string.Empty, "a")));

        result.Single(MergeCodes.EmptyNamespace).Message.Should().Contain("policies");
    }

    [Fact]
    public void ProfileDoesNotRunWhenAnEarlierStageFailed()
    {
        var profile = new RecordingProfile();

        var result = Run(profile, Source("a", "not json"));

        result.Succeeded.Should().BeFalse();
        profile.Calls.Should().Be(0);
    }

    [Fact]
    public void WarningsDoNotStopTheProfile()
    {
        var profile = new RecordingProfile();

        Run(profile, Source("a", Schema(Ns("Billing")), externals: Externals("Billing", "x"), assemblyName: "y")).ShouldSucceed();

        profile.Calls.Should().Be(1);
    }

    [Fact]
    public void ProfileInputDescribesTheMergedResult()
    {
        var profile = new RecordingProfile();
        var policy = Policy("p", "template", "permit (principal == ?principal, action, resource);");
        var a = Source("a", Schema(Ns("One")), Policies("One", "a", policy));
        var b = Source("b", Schema(Ns("Two")), Policies("Two", "b", policy));

        Run(profile, b, a).ShouldSucceed();

        var input = profile.LastInput!;
        input.Namespaces.Select(n => n.Name).Should().Equal("One", "Two");
        input.Namespaces[0].Sources.Should().Equal("a");
        input.Policies.Should().ContainSingle().Which.Should().Match<ProfilePolicy>(p => p.Name == "p" && p.Kind == "template" && p.Sources.Count == 2);
        input.SourceNamespaces.Select(s => (s.Source, s.File, s.Namespace)).Should().Equal(
            ("a", "externals", "a"),
            ("a", "policies", "One"),
            ("b", "externals", "b"),
            ("b", "policies", "Two"));
        input.CompactSchemaByteCount.Should().BeGreaterThan(0);
    }

    [Fact]
    public void CustomProfileIsUsedWithoutAnyChangeToTheMergeCode()
    {
        var profile = new MaxOneNamespaceProfile();

        var result = Run(profile, Source("a", Schema(Ns("One"), Ns("Two"))));

        var diagnostic = result.Single("CUSTOM001");
        diagnostic.Message.Should().Contain("2");
        result.Report.Profile.Should().Be("max-one");
        Run(profile, Source("a", Schema(Ns("One")))).ShouldSucceed();
    }

    [Fact]
    public void RegistryListsAndFindsProfiles()
    {
        TargetProfiles.Names.Should().Equal("verified-permissions");
        TargetProfiles.Find("Verified-Permissions")!.Name.Should().Be("verified-permissions");
        TargetProfiles.Find("plain-cedar").Should().BeNull();
        TargetProfiles.Find("verified-permissions", new ProfileLimits { MaxTemplates = 1 }).Should().BeOfType<VerifiedPermissionsProfile>();
    }

    [Fact]
    public void ProfileNameAppearsInTheReport()
    {
        Run(Source("a", Schema(Ns("Billing")))).Report.Profile.Should().Be("verified-permissions");
    }

    private sealed class RecordingProfile : ITargetProfile
    {
        public string Name => "recording";

        public int Calls { get; private set; }

        public ProfileInput? LastInput { get; private set; }

        public IReadOnlyList<MergeDiagnostic> Check(ProfileInput input)
        {
            Calls++;
            LastInput = input;
            return Array.Empty<MergeDiagnostic>();
        }
    }

    private sealed class MaxOneNamespaceProfile : ITargetProfile
    {
        public string Name => "max-one";

        public IReadOnlyList<MergeDiagnostic> Check(ProfileInput input) =>
            input.Namespaces.Count > 1
                ? new[] { new MergeDiagnostic("CUSTOM001", MergeSeverity.Error, $"Found {input.Namespaces.Count} namespaces.", Array.Empty<string>()) }
                : Array.Empty<MergeDiagnostic>();
    }
}

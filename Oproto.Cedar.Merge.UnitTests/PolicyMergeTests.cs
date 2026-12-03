using static Oproto.Cedar.Merge.UnitTests.Frag;

namespace Oproto.Cedar.Merge.UnitTests;

public class PolicyMergeTests
{
    private static readonly string EmptySchema = Schema(Ns("Billing"));

    private static FragmentSource WithPolicies(string name, params string[] policies) =>
        Source(name, EmptySchema, Policies("Billing", name, policies));

    [Fact]
    public void IdenticalPolicyInTwoSourcesIsMergedWithBothSources()
    {
        var policy = Policy("p", "static", "permit (principal, action, resource);", "Allows all.");

        var result = Run(WithPolicies("b", policy), WithPolicies("a", policy));

        result.ShouldSucceed();
        result.Report.Counts.Policies.Should().Be(1);
        result.PolicyManifestJson!.Should().Contain("\"sources\": [\n        \"a\",\n        \"b\"\n      ]");
    }

    [Fact]
    public void DifferentStatementIsAConflictNamingBothSourcesAndThePath()
    {
        var one = Policy("p", "static", "permit (principal, action, resource);");
        var two = Policy("p", "static", "forbid (principal, action, resource);");

        var result = Run(WithPolicies("a", one), WithPolicies("b", two));

        var diagnostic = result.Single(MergeCodes.PolicyConflict);
        diagnostic.Sources.Should().Equal("a", "b");
        diagnostic.Path.Should().Be("/policies/p");
        result.ShouldHaveNoOutputs();
    }

    [Fact]
    public void DifferentKindIsAConflict()
    {
        var one = Policy("p", "static", "permit (principal, action, resource);");
        var two = Policy("p", "template", "permit (principal, action, resource);");

        Run(WithPolicies("a", one), WithPolicies("b", two)).Single(MergeCodes.PolicyConflict);
    }

    [Fact]
    public void DifferentDescriptionIsAConflictAndAbsentEqualsAbsent()
    {
        var plain = Policy("p", "static", "s");
        var described = Policy("p", "static", "s", "Text");

        Run(WithPolicies("a", plain), WithPolicies("b", plain)).ShouldSucceed();
        Run(WithPolicies("a", plain), WithPolicies("b", described)).Single(MergeCodes.PolicyConflict);
    }

    [Fact]
    public void PolicyNamesAreComparedOrdinally()
    {
        var upper = Policy("Read", "static", "s1");
        var lower = Policy("read", "static", "s2");

        var result = Run(WithPolicies("a", upper, lower));

        result.ShouldSucceed();
        result.Report.Counts.Policies.Should().Be(2);
    }

    [Fact]
    public void UnknownKindIsALayoutError()
    {
        var diagnostic = Run(WithPolicies("a", Policy("p", "weird", "s"))).Single(MergeCodes.InvalidLayout);

        diagnostic.Path.Should().Be("/policies/0/kind");
        diagnostic.Message.Should().Contain("'weird'");
    }

    [Fact]
    public void ManifestIsSortedByNameAndKeepsTheMemberOrder()
    {
        var result = Run(WithPolicies("a", Policy("zeta", "static", "z"), Policy("alpha", "template", "x", "D")));

        result.PolicyManifestJson.Should().Be(
            """
            {
              "formatVersion": 1,
              "policies": [
                {
                  "name": "alpha",
                  "kind": "template",
                  "description": "D",
                  "statement": "x",
                  "sources": [
                    "a"
                  ]
                },
                {
                  "name": "zeta",
                  "kind": "static",
                  "statement": "z",
                  "sources": [
                    "a"
                  ]
                }
              ]
            }
            """.ReplaceLineEndings("\n"));
        result.PolicyStatements().Should().Be("x\n\nz");
    }

    [Fact]
    public void SourceWithoutPoliciesFileContributesNothing()
    {
        var result = Run(Source("a", EmptySchema));

        result.ShouldSucceed();
        result.PolicyManifestJson.Should().Be("{\n  \"formatVersion\": 1,\n  \"policies\": []\n}");
        result.PolicyStatements().Should().BeEmpty();
    }
}

using System.Text.Json;

namespace Oproto.Cedar.SourceGenerator.UnitTests;

/// <summary>
/// What the generator makes of policies: raw text and templates, the manifest, and the translation of typed policies into Cedar
/// text. The diagnostics are tested in DiagnosticTests, and whole sample projects in GoldenTests.
/// </summary>
public class PolicyTests
{
    private sealed record Entry(string Name, string Kind, string? Description, string Statement);

    private static IReadOnlyList<Entry> Manifest(GeneratorRun run)
    {
        run.PoliciesJson.Should().NotBeNull();
        using var document = JsonDocument.Parse(run.PoliciesJson!);
        return document.RootElement.GetProperty("policies").EnumerateArray()
            .Select(element => new Entry(
                element.GetProperty("name").GetString()!,
                element.GetProperty("kind").GetString()!,
                element.TryGetProperty("description", out var description) ? description.GetString() : null,
                element.GetProperty("statement").GetString()!))
            .ToList();
    }

    private static GeneratorRun RunRaw(string members, string? cedarNamespace = "T") =>
        GeneratorHarness.Run(Sources.Bare("public static class Policies\n{\n" + members + "\n}", cedarNamespace));

    // ---- raw policies and templates ---------------------------------------------------------------------------

    [Fact]
    public void ARawPolicy_IsAStaticEntry_WithTheMemberNameAndTheTextUnchanged()
    {
        var run = RunRaw("[CedarPolicy] public const string Allow = \"permit (principal, action, resource);\";");

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        Manifest(run).Should().Equal(new Entry("Allow", "static", null, "permit (principal, action, resource);"));
    }

    [Theory]
    [InlineData("permit (principal == ?principal, action, resource);", "template")]
    [InlineData("permit (principal, action, resource == ?resource);", "template")]
    [InlineData("permit (principal == ?principal, action, resource == ?resource);", "template")]
    [InlineData("permit (principal, action, resource) when { true };", "static")]
    [InlineData("permit (principal, action, resource) when { context.?other == 1 };", "static")]
    [InlineData("permit (principal, action, resource) when { resource.Name == \\\"?resource\\\" };", "template")]
    [InlineData("// ?principal\\npermit (principal, action, resource);", "template")]
    [InlineData("permit (principal == ?Principal, action, resource);", "static")]
    public void ARawPolicy_IsATemplate_WhenItContainsAPlaceholder(string text, string kind)
    {
        var run = RunRaw("[CedarPolicy] public const string P = \"" + text + "\";");

        run.Diagnostics.Should().BeEmpty();
        Manifest(run).Single().Kind.Should().Be(kind);
    }

    [Fact]
    public void ARawPolicy_KeepsItsTextExceptForTheLineEndings()
    {
        const string Text = "  @id(\\\"kept\\\")\\r\\npermit (\\r\\n    principal,\\ract,\\r\\n    resource\\n);  \\r\\n";
        var run = RunRaw("[CedarPolicy] public const string P = \"" + Text + "\";");

        run.Diagnostics.Should().BeEmpty();
        Manifest(run).Single().Statement.Should().Be("  @id(\"kept\")\npermit (\n    principal,\nact,\n    resource\n);  \n");
    }

    [Fact]
    public void ARawPolicy_CanBeAConstantExpressionOfOtherConstants()
    {
        var run = RunRaw("""
            private const string Head = "permit (principal, action, ";
            [CedarPolicy] private const string P = Head + "resource);";
            """);

        run.Diagnostics.Should().BeEmpty();
        Manifest(run).Single().Statement.Should().Be("permit (principal, action, resource);");
    }

    [Fact]
    public void RawPolicies_CanBeDeclaredWithOneFieldDeclaration_InAnyKindOfType()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public static class Policies
            {
                [CedarPolicy] public const string A = "permit (principal, action, resource);", B = "forbid (principal, action, resource);";
            }
            internal struct InAStruct { [CedarPolicy] public const string C = "permit (principal, action, resource) when { true };"; }
            public class Outer { public class Inner { [CedarPolicy] private const string D = "permit (principal, action, resource) when { false };"; } }
            """));

        run.Diagnostics.Should().BeEmpty();
        Manifest(run).Select(entry => entry.Name).Should().Equal("A", "B", "C", "D");
    }

    // ---- the manifest -----------------------------------------------------------------------------------------

    [Fact]
    public void TheManifest_HasTheNamespace_AndEntriesSortedByNameOrdinally()
    {
        var run = RunRaw("""
            [CedarPolicy] public const string b = "forbid (principal, action, resource);";
            [CedarPolicy] public const string B = "forbid (principal, action, resource);";
            [CedarPolicy] public const string a = "forbid (principal, action, resource);";
            [CedarPolicy] public const string _a = "forbid (principal, action, resource);";
            [CedarPolicy] public const string A1 = "forbid (principal, action, resource);";
            """, "Billing");

        using var document = JsonDocument.Parse(run.PoliciesJson!);
        document.RootElement.GetProperty("namespace").GetString().Should().Be("Billing");
        document.RootElement.EnumerateObject().Select(property => property.Name).Should().Equal("formatVersion", "assembly", "namespace", "policies");
        Manifest(run).Select(entry => entry.Name).Should().Equal("A1", "B", "_a", "a", "b");
    }

    [Fact]
    public void AManifestEntry_HasTheMembersInOrder_AndTheDescriptionOnlyWhenItIsSet()
    {
        var run = RunRaw("""
            [CedarPolicy(Description = "Why.")] public const string A = "forbid (principal, action, resource);";
            [CedarPolicy] public const string B = "forbid (principal, action, resource);";
            [CedarPolicy(Description = "")] public const string C = "forbid (principal, action, resource);";
            """);

        using var document = JsonDocument.Parse(run.PoliciesJson!);
        var entries = document.RootElement.GetProperty("policies").EnumerateArray().ToList();
        entries[0].EnumerateObject().Select(property => property.Name).Should().Equal("name", "kind", "description", "statement");
        entries[1].EnumerateObject().Select(property => property.Name).Should().Equal("name", "kind", "statement");
        entries[2].EnumerateObject().Select(property => property.Name).Should().Equal("name", "kind", "description", "statement");
        entries[2].GetProperty("description").GetString().Should().BeEmpty();
    }

    [Fact]
    public void AnEntry_WithQuotesAndNewlinesInItsNameAndDescription_IsEscapedAsJson()
    {
        var run = RunRaw("[CedarPolicy(Name = \"a\\\"b\\\\c\", Description = \"line one\\nline \\\"two\\\"\")] public const string P = \"permit (principal, action, resource);\";");

        run.Diagnostics.Should().BeEmpty();
        var entry = Manifest(run).Single();
        entry.Name.Should().Be("a\"b\\c");
        entry.Description.Should().Be("line one\nline \"two\"");
    }

    [Fact]
    public void ThePolicyName_IsThePinnedName_SoRenamingTheMemberKeepsTheManifest()
    {
        var before = RunRaw("[CedarPolicy(Name = \"stable-name\")] public const string BeforeRename = \"permit (principal, action, resource);\";");
        var after = RunRaw("[CedarPolicy(Name = \"stable-name\")] public const string AfterRename = \"permit (principal, action, resource);\";");

        before.Diagnostics.Should().BeEmpty();
        Manifest(before).Single().Name.Should().Be("stable-name");
        after.PoliciesJson.Should().Be(before.PoliciesJson);

        // Without the pin the name follows the member.
        RunRaw("[CedarPolicy] public const string BeforeRename = \"permit (principal, action, resource);\";").PoliciesJson
            .Should().NotBe(RunRaw("[CedarPolicy] public const string AfterRename = \"permit (principal, action, resource);\";").PoliciesJson);
    }

    [Fact]
    public void TheNamespaceConstant_AndTheManifest_AgreeOnTheNamespace()
    {
        var run = RunRaw("[CedarPolicy] public const string P = \"permit (principal, action, resource);\";", "Acme::Billing");

        run.Namespace.Should().Be("Acme::Billing");
        using var document = JsonDocument.Parse(run.PoliciesJson!);
        document.RootElement.GetProperty("namespace").GetString().Should().Be("Acme::Billing");
    }

    [Fact]
    public void ThePoliciesConstant_IsGenerated_OnlyWhenThereIsAPolicy()
    {
        var with = GeneratorHarness.Run(Sources.RawPolicies);
        var without = GeneratorHarness.Run(Sources.Invoice);

        with.GeneratedSource.Should().Contain("public const string PoliciesJson = @\"");
        with.GeneratedSource!.IndexOf("ExternalsJson", StringComparison.Ordinal).Should().BeLessThan(with.GeneratedSource.IndexOf("PoliciesJson", StringComparison.Ordinal));
        without.GeneratedSource.Should().NotContain("PoliciesJson");
        without.PoliciesJson.Should().BeNull();
    }

    [Fact]
    public void ThePolicySource_DoesNotChangeTheSchemaOrTheExternals()
    {
        // The policies are no part of the schema: the same project without its policies has the same two documents.
        // The policy attribute is replaced by an attribute of the same shape that the generator does not know.
        var withPolicies = GeneratorHarness.Run(Sources.TypedPolicies);
        var withoutPolicies = GeneratorHarness.Run(
            Sources.TypedPolicies.Replace("[CedarPolicy", "[Dummy")
            + "\npublic sealed class DummyAttribute : System.Attribute { public string? Name { get; set; } public string? Description { get; set; } }\n");

        withPolicies.SchemaJson.Should().NotBeNull();
        withoutPolicies.SchemaJson.Should().NotBeNull();
        withPolicies.SchemaJson.Should().Be(withoutPolicies.SchemaJson);
        withPolicies.ExternalsJson.Should().Be(withoutPolicies.ExternalsJson);
        withoutPolicies.PoliciesJson.Should().BeNull();
    }

    // ---- typed policies: the shape of the statement -----------------------------------------------------------

    private const string PolicyTypes = """
        [CedarExternal("Identity::User")]
        public sealed class UserRef
        {
            [CedarAttribute] public string Department { get; set; } = "";
            [CedarAttribute] public HashSet<string> Roles { get; set; } = new();
            [CedarAttribute] public long Level { get; set; }
        }
        [CedarExternal("Identity::Group")] public sealed class GroupRef { }
        [CedarEnum(CedarEnumRepresentation.String)] public enum Color { Red, Green }
        [CedarEnum(CedarEnumRepresentation.Long)] public enum Level { Low = 1, High = 2, Negative = -3 }
        [CedarRecord] public class Address { [CedarAttribute] public string City { get; set; } = ""; }
        [CedarEntity]
        public class Invoice
        {
            [CedarAttribute] public string Number { get; set; } = "";
            [CedarAttribute] public char Initial { get; set; }
            [CedarAttribute] public long Quantity { get; set; }
            [CedarAttribute] public Color Color { get; set; }
            [CedarAttribute] public Level Level { get; set; }
            [CedarAttribute] public string? Notes { get; set; }
            [CedarAttribute] public bool Locked { get; set; }
            [CedarAttribute] public HashSet<string> Tags { get; set; } = new();
            [CedarAttribute] public HashSet<Color> Colors { get; set; } = new();
            [CedarAttribute] public HashSet<long> Counts { get; set; } = new();
            [CedarAttribute] public Address Ship { get; set; } = new();
            [CedarAttribute] public UserRef Owner { get; set; } = new();
        }
        [CedarEntity]
        public class Odd
        {
            [CedarAttribute(Name = "if")] public string Keyword { get; set; } = "";
            [CedarAttribute(Name = "ship-to")] public string Hyphen { get; set; } = "";
            [CedarAttribute(Name = "Größe")] public string Unicode { get; set; } = "";
            [CedarAttribute(Name = "1abc")] public string Digit { get; set; } = "";
            [CedarAttribute(Name = "ok_1")] public string Underscore { get; set; } = "";
            [CedarAttribute(Name = "principal")] public string Variable { get; set; } = "";
            [CedarAttribute(Name = "Weird \"name\"")] public string Quote { get; set; } = "";
            [CedarAttribute(Name = "has")] public string Has { get; set; } = "";
        }
        [CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
        public static class Acts
        {
            [CedarAction] public const string Read = "read";
        }
        """;

    private static string TypedSource(string policies, string cedarNamespace = "T") =>
        Sources.Bare(PolicyTypes + "\npublic static class Policies\n{\npublic const string Text = \"t\";\n" + policies + "\n}\n", cedarNamespace);

    private const string Scope = "principal: p => p.Is<UserRef>(), action: a => a.Equals(Acts.Read), resource: r => r.Is<Invoice>()";

    private static string Statement(string members, string cedarNamespace = "T")
    {
        var run = GeneratorHarness.Run(TypedSource(members, cedarNamespace));
        run.Diagnostics.Select(d => d.ToString()).Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        return Manifest(run).Single().Statement;
    }

    // The text of the single when clause of "Policy.Permit(scope).When((p, r) => expression)".
    private static string Condition(string expression)
    {
        var statement = Statement("[CedarPolicy] public static Policy P => Policy.Permit(" + Scope + ").When((p, r) => " + expression + ");");
        var start = statement.IndexOf("\nwhen { ", StringComparison.Ordinal) + "\nwhen { ".Length;
        return statement.Substring(start, statement.Length - start - " };".Length);
    }

    [Theory]
    [InlineData("r.Locked", "resource.Locked")]
    [InlineData("!r.Locked", "!resource.Locked")]
    [InlineData("!!r.Locked", "!!resource.Locked")]
    [InlineData("true", "true")]
    [InlineData("r.Locked == true", "resource.Locked == true")]
    [InlineData("r.Locked != false", "resource.Locked != false")]
    [InlineData("r.Locked && r.Quantity > 1", "resource.Locked && resource.Quantity > 1")]
    [InlineData("r.Locked || r.Quantity > 1", "resource.Locked || resource.Quantity > 1")]
    [InlineData("r.Locked || r.Quantity > 1 && p.Level > 2", "resource.Locked || resource.Quantity > 1 && principal.Level > 2")]
    [InlineData("(r.Locked || r.Quantity > 1) && p.Level > 2", "(resource.Locked || resource.Quantity > 1) && principal.Level > 2")]
    [InlineData("r.Locked && (r.Quantity > 1 && p.Level > 2)", "resource.Locked && resource.Quantity > 1 && principal.Level > 2")]
    [InlineData("r.Locked || (r.Quantity > 1 || p.Level > 2)", "resource.Locked || resource.Quantity > 1 || principal.Level > 2")]
    [InlineData("(r.Locked && r.Quantity > 1) || p.Level > 2", "resource.Locked && resource.Quantity > 1 || principal.Level > 2")]
    [InlineData("r.Locked && (r.Quantity > 1 || p.Level > 2) && r.Number == \"x\"", "resource.Locked && (resource.Quantity > 1 || principal.Level > 2) && resource.Number == \"x\"")]
    [InlineData("!(r.Locked && r.Quantity > 1)", "!(resource.Locked && resource.Quantity > 1)")]
    [InlineData("!(r.Locked || r.Quantity > 1)", "!(resource.Locked || resource.Quantity > 1)")]
    [InlineData("!(r.Quantity > 1)", "!(resource.Quantity > 1)")]
    [InlineData("!(r.Quantity == 1)", "!(resource.Quantity == 1)")]
    [InlineData("!Policy.Has(r.Notes)", "!(resource has Notes)")]
    [InlineData("!r.Tags.Contains(\"x\")", "!resource.Tags.contains(\"x\")")]
    [InlineData("!(!r.Locked)", "!!resource.Locked")]
    [InlineData("(r.Quantity > 1) == r.Locked", "(resource.Quantity > 1) == resource.Locked")]
    [InlineData("r.Quantity > 1 == r.Locked", "(resource.Quantity > 1) == resource.Locked")]
    [InlineData("r.Locked == (r.Quantity > 1)", "resource.Locked == (resource.Quantity > 1)")]
    [InlineData("(r.Locked == true) == false", "(resource.Locked == true) == false")]
    [InlineData("r.Locked == !r.Locked", "resource.Locked == !resource.Locked")]
    [InlineData("!r.Locked == r.Locked", "!resource.Locked == resource.Locked")]
    [InlineData("Policy.Has(r.Notes) == r.Locked", "(resource has Notes) == resource.Locked")]
    [InlineData("Policy.Has(r.Notes) && r.Notes == \"n\"", "resource has Notes && resource.Notes == \"n\"")]
    [InlineData("Policy.Has(r.Ship.City)", "resource.Ship has City")]
    [InlineData("Policy.Has(r.Owner.Department)", "resource.Owner has Department")]
    public void TypedConditions_AreWrittenWithTheParenthesesThatCedarNeeds(string expression, string expected) =>
        Condition(expression).Should().Be(expected);

    [Theory]
    [InlineData("r.Quantity == 5", "resource.Quantity == 5")]
    [InlineData("r.Quantity != -1", "resource.Quantity != -1")]
    [InlineData("r.Quantity < 5L", "resource.Quantity < 5")]
    [InlineData("r.Quantity <= 5u", "resource.Quantity <= 5")]
    [InlineData("r.Quantity >= (byte)5", "resource.Quantity >= 5")]
    [InlineData("r.Quantity > 1 + 2", "resource.Quantity > 3")]
    [InlineData("r.Quantity == long.MaxValue", "resource.Quantity == 9223372036854775807")]
    [InlineData("r.Quantity == long.MinValue", "resource.Quantity == -9223372036854775808")]
    [InlineData("r.Quantity == p.Level", "resource.Quantity == principal.Level")]
    [InlineData("r.Number == \"x\"", "resource.Number == \"x\"")]
    [InlineData("r.Number == Policies.Text", "resource.Number == \"t\"")]
    [InlineData("r.Number == \"a\" + \"b\"", "resource.Number == \"ab\"")]
    [InlineData("r.Number == \"\"", "resource.Number == \"\"")]
    [InlineData("r.Number == \"q\\\"uote\\\\back\\nline\\ttab\\u0001end\"", "resource.Number == \"q\\\"uote\\\\back\\u{a}line\\u{9}tab\\u{1}end\"")]
    [InlineData("r.Number == \"\\u007f\\u0085\\u2028é😀\"", "resource.Number == \"\\u{7f}\\u{85}\\u{2028}é😀\"")]
    [InlineData("r.Initial == 'x'", "resource.Initial == \"x\"")]
    [InlineData("r.Initial == '\\''", "resource.Initial == \"'\"")]
    [InlineData("r.Color == Color.Green", "resource.Color == \"Green\"")]
    [InlineData("r.Color != Color.Red", "resource.Color != \"Red\"")]
    [InlineData("r.Level == Level.High", "resource.Level == 2")]
    [InlineData("r.Level > Level.Low", "resource.Level > 1")]
    [InlineData("r.Level >= Level.Negative", "resource.Level >= -3")]
    [InlineData("r.Level == (Level)2", "resource.Level == 2")]
    [InlineData("r.Color == (Color)1", "resource.Color == \"Green\"")]
    [InlineData("r.Owner == p", "resource.Owner == principal")]
    [InlineData("r.Owner.Department == p.Department", "resource.Owner.Department == principal.Department")]
    [InlineData("p == r.Owner", "principal == resource.Owner")]
    [InlineData("r.Tags.Contains(\"x\")", "resource.Tags.contains(\"x\")")]
    [InlineData("r.Tags.Contains(p.Department)", "resource.Tags.contains(principal.Department)")]
    [InlineData("p.Roles.Contains(r.Number)", "principal.Roles.contains(resource.Number)")]
    [InlineData("r.Colors.Contains(Color.Red)", "resource.Colors.contains(\"Red\")")]
    [InlineData("r.Counts.Contains(5)", "resource.Counts.contains(5)")]
    [InlineData("r.Counts.Contains(p.Level)", "resource.Counts.contains(principal.Level)")]
    [InlineData("r.Ship.City == p.Department", "resource.Ship.City == principal.Department")]
    public void TypedConditions_WriteOperandsAndConstants(string expression, string expected) =>
        Condition(expression).Should().Be(expected);

    [Fact]
    public void AnEnumMemberThatHasTwoNames_IsWrittenWithTheNameOfTheConstantThatWasReferenced()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarEnum(CedarEnumRepresentation.String)] public enum State { Open = 1, Active = 1, Closed = 2 }
            [CedarEntity] public class Ticket { [CedarAttribute] public State State { get; set; } }
            public static class Policies
            {
                [CedarPolicy] public static Policy P => Policy.Permit(principal: p => p.Any(), action: a => a.Any(), resource: r => r.Is<Ticket>())
                    .When((p, r) => r.State == State.Active);
                [CedarPolicy] public static Policy Q => Policy.Permit(principal: p => p.Any(), action: a => a.Any(), resource: r => r.Is<Ticket>())
                    .When((p, r) => r.State == (State)1);
            }
            """));

        run.Diagnostics.Should().BeEmpty();
        Manifest(run).Select(entry => entry.Statement).Should().Equal(
            "permit (\n    principal,\n    action,\n    resource is T::Ticket\n)\nwhen { resource.State == \"Active\" };",
            "permit (\n    principal,\n    action,\n    resource is T::Ticket\n)\nwhen { resource.State == \"Open\" };");
    }

    [Theory]
    [InlineData("r.Keyword", "resource[\"if\"]")]
    [InlineData("r.Hyphen", "resource[\"ship-to\"]")]
    [InlineData("r.Unicode", "resource[\"Größe\"]")]
    [InlineData("r.Digit", "resource[\"1abc\"]")]
    [InlineData("r.Underscore", "resource.ok_1")]
    [InlineData("r.Variable", "resource.principal")]
    [InlineData("r.Quote", "resource[\"Weird \\\"name\\\"\"]")]
    [InlineData("r.Has", "resource[\"has\"]")]
    public void AnAttributeName_IsWrittenAfterADotOnlyWhenCedarAllowsIt(string path, string expected)
    {
        var statement = Statement("[CedarPolicy] public static Policy P => Policy.Permit(principal: p => p.Any(), action: a => a.Any(), resource: r => r.Is<Odd>())"
            + ".When((p, r) => " + path + " == \"x\");");

        statement.Should().Contain("when { " + expected + " == \"x\" }");
    }

    [Theory]
    [InlineData("r.Keyword", "resource has \"if\"")]
    [InlineData("r.Hyphen", "resource has \"ship-to\"")]
    [InlineData("r.Underscore", "resource has ok_1")]
    [InlineData("r.Variable", "resource has principal")]
    [InlineData("r.Has", "resource has \"has\"")]
    public void HasWritesAnAttributeNameAsAnIdentifierOrAsAString(string path, string expected)
    {
        var statement = Statement("[CedarPolicy] public static Policy P => Policy.Permit(principal: p => p.Any(), action: a => a.Any(), resource: r => r.Is<Odd>())"
            + ".When((p, r) => Policy.Has(" + path + "));");

        statement.Should().Contain("when { " + expected + " }");
    }

    [Fact]
    public void PermitAndForbid_AreWrittenAsPermitAndForbid_AndTheConditionsKeepTheirOrder()
    {
        var statement = Statement("""
            [CedarPolicy] public static Policy P => Policy.Forbid(principal: p => p.Any(), action: a => a.Any(), resource: r => r.Any())
                .Unless((p, r) => true)
                .When((p, r) => false)
                .Unless((p, r) => true);
            """);

        statement.Should().Be("forbid (\n    principal,\n    action,\n    resource\n)\nunless { true }\nwhen { false }\nunless { true };");
    }

    [Fact]
    public void AStatementWithoutConditions_EndsAfterTheScope()
    {
        Statement("[CedarPolicy] public static Policy P => Policy.Permit(" + Scope + ");").Should().Be(
            "permit (\n    principal is Identity::User,\n    action == T::Action::\"read\",\n    resource is T::Invoice\n);");
    }

    [Fact]
    public void TheScopeArguments_CanBeWrittenByPositionOrByNameInAnyOrder()
    {
        var named = Statement("[CedarPolicy] public static Policy P => Policy.Permit(" + Scope + ");");
        var positional = Statement("[CedarPolicy] public static Policy P => Policy.Permit(p => p.Is<UserRef>(), a => a.Equals(Acts.Read), r => r.Is<Invoice>());");
        var shuffled = Statement("[CedarPolicy] public static Policy P => Policy.Permit(resource: r => r.Is<Invoice>(), principal: p => p.Is<UserRef>(), action: a => a.Equals(Acts.Read));");
        var parenthesized = Statement("[CedarPolicy] public static Policy P => (Policy.Permit(" + Scope + ").When((p, r) => true));");

        positional.Should().Be(named);
        shuffled.Should().Be(named);
        parenthesized.Should().Be(named.Replace(");", ")\nwhen { true };"));
    }

    [Theory]
    [InlineData("p.Any()", "principal")]
    [InlineData("p.Is<UserRef>()", "principal is Identity::User")]
    [InlineData("p.Is<Invoice>()", "principal is T::Invoice")]
    [InlineData("p.In(Policy.Entity<GroupRef>(\"g\"))", "principal in Identity::Group::\"g\"")]
    [InlineData("p.IsIn<UserRef, GroupRef>(Policy.Entity<GroupRef>(\"g\"))", "principal is Identity::User in Identity::Group::\"g\"")]
    [InlineData("p.IsIn<Invoice, Invoice>(Policy.Entity<Invoice>(\"i\"))", "principal is T::Invoice in T::Invoice::\"i\"")]
    [InlineData("p.Equals(Policy.Entity<UserRef>(\"alice\"))", "principal == Identity::User::\"alice\"")]
    [InlineData("p.Equals(Policy.Entity<UserRef>(\"a\\\"b\\\\c\"))", "principal == Identity::User::\"a\\\"b\\\\c\"")]
    [InlineData("p.Equals(Policy.Entity<UserRef>(\"\"))", "principal == Identity::User::\"\"")]
    public void TheScopeMethods_AreWrittenAsTheirCedarForms(string principal, string expected)
    {
        var statement = Statement("[CedarPolicy] public static Policy P => Policy.Permit(principal: p => " + principal + ", action: a => a.Any(), resource: r => r.Any());");

        statement.Should().StartWith("permit (\n    " + expected + ",\n    action,\n    resource\n)");
    }

    [Fact]
    public void TheNamespace_PrefixesTheLocalNamesOnly_AndTheActionTypeInTheScope()
    {
        var statement = Statement("[CedarPolicy] public static Policy P => Policy.Permit(" + Scope + ").When((p, r) => r.Locked);", "Acme::Billing");

        statement.Should().Be(
            "permit (\n    principal is Identity::User,\n    action == Acme::Billing::Action::\"read\",\n    resource is Acme::Billing::Invoice\n)\nwhen { resource.Locked };");
    }

    [Fact]
    public void AnEmptyNamespace_WritesNoPrefix()
    {
        var statement = Statement("[CedarPolicy] public static Policy P => Policy.Permit(" + Scope + ");", "");

        statement.Should().Be("permit (\n    principal is Identity::User,\n    action == Action::\"read\",\n    resource is Invoice\n);");
    }

    [Fact]
    public void TheContextOfAnEnumAction_CanBeRead()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarEntity] public class Doc { }
            [CedarRecord] public class Reason { [CedarAttribute] public string Why { get; set; } = ""; }
            [CedarActions(Resource = typeof(Doc))] public enum DocAction { [CedarAction] Open, [CedarAction(Context = typeof(Reason))] Close }
            public static class Policies
            {
                [CedarPolicy] public static Policy P => Policy.Permit(principal: p => p.Any(), action: a => a.Equals(DocAction.Close), resource: r => r.Is<Doc>())
                    .When<Reason>((p, r, c) => c.Why == "done");
            }
            """));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        Manifest(run).Single().Statement.Should().Contain("when { context.Why == \"done\" }");
    }

    [Fact]
    public void TheContextOfTheContainerDefault_IsReadWhenTheActionDeclaresNone()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarEntity] public class Doc { }
            [CedarRecord] public class Reason { [CedarAttribute] public string Why { get; set; } = ""; }
            [CedarActions(Resource = typeof(Doc), Context = typeof(Reason))] public static class DocActions
            {
                [CedarAction] public const string Inherits = "inherits";
            }
            public static class Policies
            {
                [CedarPolicy] public static Policy P => Policy.Permit(principal: p => p.Any(), action: a => a.Equals(DocActions.Inherits), resource: r => r.Is<Doc>())
                    .When<Reason>((p, r, c) => c.Why == "done");
            }
            """));

        run.Diagnostics.Should().BeEmpty();
        Manifest(run).Single().Statement.Should().Contain("when { context.Why == \"done\" }");
    }

    private const string ActionSetTypes = """
        [CedarEntity] public class Doc { }
        [CedarRecord] public class Reason { [CedarAttribute] public string Why { get; set; } = ""; }
        [CedarActions(Resource = typeof(Doc), Context = typeof(Reason))]
        public static class DocActions
        {
            [CedarAction] public const string Open = "open";
            [CedarAction] public const string Close = "close";
            [CedarAction] public const string Archive = "archive";
        }
        [CedarActions(Resource = typeof(Doc))] public enum DocAction { [CedarAction] Print, [CedarAction] Share }
        """;
    [Theory]
    [InlineData("DocActions.Open, DocActions.Close", "[T::Action::\"open\", T::Action::\"close\"]")]
    [InlineData("DocAction.Share, DocAction.Print", "[T::Action::\"Share\", T::Action::\"Print\"]")]
    [InlineData("DocActions.Close, DocAction.Print, DocActions.Open", "[T::Action::\"close\", T::Action::\"Print\", T::Action::\"open\"]")]
    [InlineData("DocActions.Open", "[T::Action::\"open\"]")]
    [InlineData("DocActions.Close, DocActions.Open, DocActions.Close, DocActions.Open", "[T::Action::\"close\", T::Action::\"open\"]")]
    [InlineData("(DocActions.Open), DocActions.Close", "[T::Action::\"open\", T::Action::\"close\"]")]
    public void AnActionSet_IsWrittenAsOneListInTheOrderWritten_WithRepeatedActionsCollapsed(string arguments, string list)
    {
        var run = GeneratorHarness.Run(Sources.Bare(ActionSetTypes + "\npublic static class Policies\n{\n"
            + "[CedarPolicy] public static Policy P => Policy.Permit(principal: p => p.Any(), action: a => a.In(" + arguments + "), resource: r => r.Is<Doc>());\n}"));
        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        Manifest(run).Single().Statement.Should().Be("permit (\n    principal,\n    action in " + list + ",\n    resource is T::Doc\n);");
    }
    [Fact]
    public void AnActionSet_CanReadTheContext_WhenEveryActionDeclaresIt()
    {
        var run = GeneratorHarness.Run(Sources.Bare(ActionSetTypes + """
            public static class Policies
            {
                [CedarPolicy] public static Policy P => Policy.Permit(principal: p => p.Any(), action: a => a.In(DocActions.Open, DocActions.Close, DocActions.Archive), resource: r => r.Is<Doc>())
                    .When<Reason>((p, r, c) => c.Why == "done");
            }
            """));
        run.Diagnostics.Should().BeEmpty();
        Manifest(run).Single().Statement.Should().Contain("action in [T::Action::\"open\", T::Action::\"close\", T::Action::\"archive\"]").And.EndWith("\nwhen { context.Why == \"done\" };");
    }
    [Fact]
    public void TheMembersOfPolicy_CanBeUsedWithoutThePolicyPrefix_AndThroughAnAlias()
    {
        // The sketch in docs/design writes Entity<GroupRef>("finance") without a prefix, which needs using static.
        // Sources.Bare writes the namespace attribute before the body, and a using directive cannot follow it.
        var run = GeneratorHarness.Run("using System.Collections.Generic;\nusing Oproto.Cedar;\nusing static Oproto.Cedar.Policy;\nusing Pol = Oproto.Cedar.Policy;\n[assembly: CedarNamespace(\"T\")]\n"
            + PolicyTypes + """
            public static class Policies
            {
                [CedarPolicy] public static Pol P => Permit(
                        principal: p => p.IsIn<UserRef, GroupRef>(Entity<GroupRef>("finance")),
                        action: a => a.Equals(Acts.Read),
                        resource: r => r.Is<Invoice>())
                    .When((p, r) => Has(r.Notes) && r.Locked);
            }
            """);

        run.Diagnostics.Should().BeEmpty();
        Manifest(run).Single().Statement.Should().Be(
            "permit (\n    principal is Identity::User in Identity::Group::\"finance\",\n    action == T::Action::\"read\",\n    resource is T::Invoice\n)\nwhen { resource has Notes && resource.Locked };");
    }

    [Fact]
    public void AMemberThatIsDeclaredAsPolicyOfTheScopeTypes_IsAPolicyToo()
    {
        var statement = Statement("[CedarPolicy] public static Policy<UserRef, Invoice> P() => Policy.Permit(" + Scope + ").When((p, r) => p.Level > r.Quantity);");

        statement.Should().EndWith("\nwhen { principal.Level > resource.Quantity };");
    }

    [Fact]
    public void UnlessCanReadTheContextToo()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarEntity] public class Doc { }
            [CedarRecord] public class Reason { [CedarAttribute] public string Why { get; set; } = ""; }
            [CedarActions(Resource = typeof(Doc))] public static class DocActions { [CedarAction(Context = typeof(Reason))] public const string Close = "close"; }
            public static class Policies
            {
                [CedarPolicy] public static Policy P => Policy.Forbid(principal: p => p.Any(), action: a => a.Equals(DocActions.Close), resource: r => r.Is<Doc>())
                    .Unless<Reason>((p, r, c) => c.Why == "done");
            }
            """));

        run.Diagnostics.Should().BeEmpty();
        Manifest(run).Single().Statement.Should().EndWith("\nunless { context.Why == \"done\" };");
    }

    [Fact]
    public void AnEnumOfAnotherAssembly_IsWrittenByItsDeclaredRepresentation()
    {
        var library = GeneratorHarness.CreateCompilation(
            "using Oproto.Cedar;\n[CedarEnum(CedarEnumRepresentation.String)] public enum LibColor { Red, Green }\n[CedarEnum(CedarEnumRepresentation.Long)] public enum LibLevel { Low = 10, High = 20 }\npublic enum LibPlain { A }",
            assemblyName: "Library").ToMetadataReference();

        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarEntity] public class Doc { [CedarAttribute] public LibColor Color { get; set; } [CedarAttribute] public LibLevel Level { get; set; } }
            public static class Policies
            {
                [CedarPolicy] public static Policy P => Policy.Permit(principal: p => p.Any(), action: a => a.Any(), resource: r => r.Is<Doc>())
                    .When((p, r) => r.Color == LibColor.Green && r.Level >= LibLevel.High);
            }
            """), new[] { library });

        run.Diagnostics.Should().BeEmpty();
        Manifest(run).Single().Statement.Should().EndWith("\nwhen { resource.Color == \"Green\" && resource.Level >= 20 };");
    }

    [Fact]
    public void ATypedPolicy_NeverWritesAnAnnotation()
    {
        var run = GeneratorHarness.Run(Sources.TypedPolicies);

        run.Diagnostics.Should().BeEmpty();
        Manifest(run).Should().NotBeEmpty();
        Manifest(run).Should().OnlyContain(entry => !entry.Statement.Contains('@') && entry.Statement.EndsWith(";", StringComparison.Ordinal));
    }

    [Fact]
    public void ATypedPolicy_IsWrittenWithUnixLineEndingsOnly()
    {
        var run = GeneratorHarness.Run(Sources.TypedPolicies.Replace("\n", "\r\n"));

        run.Diagnostics.Should().BeEmpty();
        Manifest(run).Should().OnlyContain(entry => !entry.Statement.Contains('\r'));
        run.PoliciesJson.Should().Be(GeneratorHarness.Run(Sources.TypedPolicies).PoliciesJson);
    }

    [Fact]
    public void TypedAndRawPolicies_CanBeMixedInOneProject()
    {
        var run = GeneratorHarness.Run(Sources.ExamplePolicies);

        run.Diagnostics.Should().BeEmpty();
        Manifest(run).Select(entry => (entry.Name, entry.Kind)).Should().Equal(
            ("ApproversNeedMfa", "static"),
            ("DelegatedRead", "template"),
            ("NobodyVoidsPaidInvoices", "static"),
            ("TenantReadsSentInvoices", "static"),
            ("finance-can-read-invoices", "static"));
    }

    // ---- robustness -------------------------------------------------------------------------------------------

    [Fact]
    public void APolicyThatIsCutOffOrDamaged_NeverMakesTheGeneratorThrow()
    {
        // The translator reads code that may be half written or wrong: an exception would disable the generator in the IDE.
        // Cut the policies at many positions and damage them at random positions with a fixed seed, so a failure repeats.
        var source = Sources.TypedPolicies;
        var start = source.IndexOf("class InvoicePolicies", StringComparison.Ordinal);
        var tokens = new[] { "p => p", "r => r", "a => a", ".When(", ".Unless(", "(p, r) =>", "Policy.", "Entity<", "Is<", "In(", "Equals(", "InvoiceActions.", "&&", "||", "!", "==", ">=", "\"" };
        var random = new Random(12345);
        var samples = new List<string>();
        for (var length = start; length < source.Length; length += 61)
        {
            samples.Add(source.Substring(0, length));
        }

        for (var i = 0; i < 40; i++)
        {
            var text = source;
            for (var change = 0; change < 3; change++)
            {
                var position = random.Next(start, text.Length - 1);
                text = random.Next(2) == 0
                    ? text.Remove(position, Math.Min(random.Next(1, 12), text.Length - position))
                    : text.Insert(position, tokens[random.Next(tokens.Length)]);
            }

            samples.Add(text);
        }

        foreach (var sample in samples)
        {
            var run = GeneratorHarness.Run(sample);

            run.GeneratorException.Should().BeNull();
        }
    }
    // ---- an action with several resource types -----------------------------------------------------------------
    private const string MultiResourceTypes = """
        [CedarExternal("Identity::User")] public sealed class UserRef { }
        [CedarEnum(CedarEnumRepresentation.String)] public enum State { Open, Closed }
        [CedarEntity] public class Invoice { [CedarAttribute] public State Status { get; set; } }
        [CedarEntity] public class Receipt { [CedarAttribute] public State Status { get; set; } [CedarAttribute] public string Memo { get; set; } = ""; }
        [CedarActions(Principals = new[] { typeof(UserRef) }, Resources = new[] { typeof(Invoice), typeof(Receipt) })]
        public static class Acts { [CedarAction] public const string View = "view"; }
        """;
    [Fact]
    public void ATypedPolicyOverAnActionWithSeveralResourceTypes_ReadsTheAttributesOfTheTypeThatItsScopeNames()
    {
        var run = GeneratorHarness.Run(Sources.Bare(MultiResourceTypes + """
            public static class Policies
            {
                [CedarPolicy] public static Policy OpenInvoices => Policy.Permit(principal: p => p.Is<UserRef>(), action: a => a.Equals(Acts.View), resource: r => r.Is<Invoice>())
                    .When((p, r) => r.Status == State.Open);
                [CedarPolicy] public static Policy MemoReceipts => Policy.Permit(principal: p => p.Is<UserRef>(), action: a => a.Equals(Acts.View), resource: r => r.Is<Receipt>())
                    .When((p, r) => r.Memo == "x");
            }
            """, "T"));
        run.Diagnostics.Select(d => d.ToString()).Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        var manifest = Manifest(run);
        manifest.Single(e => e.Name == "OpenInvoices").Statement.Should().Be(
            "permit (\n    principal is Identity::User,\n    action == T::Action::\"view\",\n    resource is T::Invoice\n)\nwhen { resource.Status == \"Open\" };");
        manifest.Single(e => e.Name == "MemoReceipts").Statement.Should().Be(
            "permit (\n    principal is Identity::User,\n    action == T::Action::\"view\",\n    resource is T::Receipt\n)\nwhen { resource.Memo == \"x\" };");
        using var schema = JsonDocument.Parse(run.SchemaJson!);
        schema.RootElement.GetProperty("T").GetProperty("actions").GetProperty("view").GetProperty("appliesTo")
            .GetProperty("resourceTypes").EnumerateArray().Select(e => e.GetString()).Should().Equal("T::Invoice", "T::Receipt");
    }
    [Fact]
    public void ATypedPolicyWithAnUnnarrowedResource_CannotReadAnAttribute()
    {
        var run = GeneratorHarness.Run(Sources.Bare(MultiResourceTypes + """
            public static class Policies
            {
                [CedarPolicy] public static Policy Any => Policy.Permit(principal: p => p.Is<UserRef>(), action: a => a.Equals(Acts.View), resource: r => r.Any())
                    .When((p, r) => r.Status == State.Open);
            }
            """, "T"));
        // r.Any() types the resource as object, so the C# compiler rejects the attribute before the generator reads the lambda.
        run.CompilationErrors.Select(d => d.Id).Should().Contain("CS1061");
    }
}

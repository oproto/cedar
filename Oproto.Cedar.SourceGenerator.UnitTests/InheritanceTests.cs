using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
namespace Oproto.Cedar.SourceGenerator.UnitTests;
/// <summary>
/// Base classes of entities and records: the generator includes the [CedarAttribute] properties of the base classes of the
/// project in the shape of the derived type (flattening), because a Cedar schema cannot express inheritance.
/// </summary>
public class InheritanceTests
{
    private static MetadataReference Library(string source) =>
        GeneratorHarness.CreateCompilation("using Oproto.Cedar;\n" + source, assemblyName: "Library").ToMetadataReference();
    // A shared base over several levels, a base that is a record itself, an override, an inline record with a base,
    // and an entity chain. Nothing here is a stub.
    private const string Inheritance = """
        using System;
        using System.Collections.Generic;
        using Oproto.Cedar;
        [assembly: CedarNamespace("Billing")]
        namespace Sample;
        // Plain abstract bases without a Cedar attribute.
        public abstract class Audited
        {
            [CedarAttribute] public string RequestId { get; set; } = "";
            public string NotExported { get; set; } = "";
        }
        public abstract class Timed : Audited
        {
            [CedarAttribute] public DateTimeOffset At { get; set; }
        }
        public abstract class Titled : Timed
        {
            [CedarAttribute] public virtual string Title { get; set; } = "";
            [CedarAttribute] public virtual string? Subtitle { get; set; }
        }
        // A context that shares fields over three levels.
        [CedarRecord]
        public class RequestContext : Timed
        {
            [CedarAttribute] public bool MfaPresent { get; set; }
        }
        // A base that is a record itself: it keeps its own definition, and the derived record repeats its attributes.
        [CedarRecord]
        public class BaseContext
        {
            [CedarAttribute] public string Tenant { get; set; } = "";
        }
        [CedarRecord]
        public class ChildContext : BaseContext
        {
            [CedarAttribute] public string Reason { get; set; } = "";
        }
        // An inline record (a plain class) whose properties come from a base.
        public class Money : Audited
        {
            [CedarAttribute] public decimal Amount { get; set; }
        }
        // An entity chain. The overrides count once: Title is marked on the base only, Subtitle on both.
        [CedarEntity]
        public class Document : Titled
        {
            public override string Title { get; set; } = "";
            [CedarAttribute] public override string? Subtitle { get; set; }
            [CedarAttribute] public Money Total { get; set; } = new();
        }
        [CedarEntity]
        public class Invoice : Document
        {
            [CedarAttribute] public string Number { get; set; } = "";
        }
        """;
    // The same shapes written directly on the types. The flattened output must be the same text.
    private const string InheritanceFlat = """
        using System;
        using System.Collections.Generic;
        using Oproto.Cedar;
        [assembly: CedarNamespace("Billing")]
        namespace Sample;
        [CedarRecord]
        public class RequestContext
        {
            [CedarAttribute] public string RequestId { get; set; } = "";
            [CedarAttribute] public DateTimeOffset At { get; set; }
            [CedarAttribute] public bool MfaPresent { get; set; }
        }
        [CedarRecord]
        public class BaseContext
        {
            [CedarAttribute] public string Tenant { get; set; } = "";
        }
        [CedarRecord]
        public class ChildContext
        {
            [CedarAttribute] public string Tenant { get; set; } = "";
            [CedarAttribute] public string Reason { get; set; } = "";
        }
        public class Money
        {
            [CedarAttribute] public string RequestId { get; set; } = "";
            [CedarAttribute] public decimal Amount { get; set; }
        }
        [CedarEntity]
        public class Document
        {
            [CedarAttribute] public string RequestId { get; set; } = "";
            [CedarAttribute] public DateTimeOffset At { get; set; }
            [CedarAttribute] public string Title { get; set; } = "";
            [CedarAttribute] public string? Subtitle { get; set; }
            [CedarAttribute] public Money Total { get; set; } = new();
        }
        [CedarEntity]
        public class Invoice
        {
            [CedarAttribute] public string RequestId { get; set; } = "";
            [CedarAttribute] public DateTimeOffset At { get; set; }
            [CedarAttribute] public string Title { get; set; } = "";
            [CedarAttribute] public string? Subtitle { get; set; }
            [CedarAttribute] public Money Total { get; set; } = new();
            [CedarAttribute] public string Number { get; set; } = "";
        }
        """;
    [Fact]
    public void Output_MatchesTheGoldenFiles()
    {
        var run = GeneratorHarness.Run(Inheritance);
        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        run.SchemaJson.Should().Be(GoldenFiles.Read("inheritance.cedarschema.json"));
        run.ExternalsJson.Should().Be(GoldenFiles.Read("inheritance.cedarexternals.json"));
    }
    [Fact]
    public void Output_IsIdenticalToTheSameShapesDeclaredDirectly()
    {
        var inherited = GeneratorHarness.Run(Inheritance);
        var direct = GeneratorHarness.Run(InheritanceFlat);
        inherited.Diagnostics.Should().BeEmpty();
        direct.Diagnostics.Should().BeEmpty();
        inherited.SchemaJson.Should().Be(direct.SchemaJson);
        inherited.ExternalsJson.Should().Be(direct.ExternalsJson);
        inherited.GeneratedSource.Should().Be(direct.GeneratedSource);
    }
    [Fact]
    public void Output_DoesNotDependOnTheFileOrder()
    {
        var files = new[]
        {
            "using Oproto.Cedar;\n[assembly: CedarNamespace(\"T\")]\nnamespace S { [CedarRecord] public class Ctx : Base { [CedarAttribute] public string Own { get; set; } = \"\"; } }",
            "using Oproto.Cedar;\nnamespace S { public abstract class Base { [CedarAttribute] public string Shared { get; set; } = \"\"; } }",
        };
        var first = GeneratorHarness.Run(files);
        var reversed = GeneratorHarness.Run(files.Reverse());
        first.Diagnostics.Should().BeEmpty();
        reversed.SchemaJson.Should().Be(first.SchemaJson);
        first.SchemaJson.Should().Contain("\"Shared\"").And.Contain("\"Own\"");
    }
    [Fact]
    public void AnOverride_IsExportedOnce_WhateverTheMarkedMember()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public abstract class Base
            {
                [CedarAttribute] public virtual string OnBase { get; set; } = "";
                public virtual string OnDerived { get; set; } = "";
                [CedarAttribute] public virtual string OnBoth { get; set; } = "";
            }
            [CedarEntity]
            public class Thing : Base
            {
                public override string OnBase { get; set; } = "";
                [CedarAttribute] public override string OnDerived { get; set; } = "";
                [CedarAttribute(Name = "Both")] public override string OnBoth { get; set; } = "";
            }
            """));
        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        // The marked member that is closest to the derived type decides the name: OnBoth is exported as Both only.
        run.SchemaJson.Should().Contain("\"OnBase\"").And.Contain("\"OnDerived\"").And.Contain("\"Both\"").And.NotContain("\"OnBoth\"");
    }
    [Fact]
    public void AStub_IsNotFlattened()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public abstract class Base { [CedarAttribute] public string FromBase { get; set; } = ""; }
            [CedarExternal("Identity::User")]
            public sealed class UserRef : Base { [CedarAttribute] public string Department { get; set; } = ""; }
            [CedarEntity(MemberOf = typeof(UserRef))] public class Doc { }
            """));
        run.Diagnostics.Should().BeEmpty();
        run.ExternalsJson.Should().Contain("\"Department\"").And.NotContain("FromBase");
    }
    [Fact]
    public void InterfacesAreNotFlattened()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public interface IShared { [CedarAttribute] string Shared { get; } }
            [CedarEntity] public class Doc : IShared { [CedarAttribute] public string Shared { get; } = ""; [CedarAttribute] public string Own { get; set; } = ""; }
            """));
        run.Diagnostics.Should().BeEmpty();
        // Shared is declared once, by the class itself.
        run.SchemaJson!.Split("\"Shared\"").Length.Should().Be(2);
    }
    [Fact]
    public void ABaseWithoutMarkedProperties_IsSilent_AndSoIsAnInheritedExceptionBase()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public class Plain { public string Name { get; set; } = ""; }
            [CedarEntity] public class Doc : Plain { [CedarAttribute] public string Own { get; set; } = ""; }
            [CedarRecord] public class Failure : Exception { [CedarAttribute] public string Code { get; set; } = ""; }
            """));
        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
    }
    // ---- CEDAR006: duplicate names introduced by inheritance --------------------------------------------------------
    [Fact]
    public void Cedar006_Fires_WhenAHidingPropertyHasTheNameOfABaseProperty()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public class Base { [CedarAttribute] public string Name { get; set; } = ""; }
            [CedarEntity]
            public class Doc : Base
            {
                [CedarAttribute] public new string Name { get; set; } = "";
            }
            """));
        run.DiagnosticIds.Should().Equal("CEDAR006");
        run.Diagnostics[0].GetMessage().Should().Contain("Attribute name 'Name'").And.Contain("in 'Doc'");
        run.HasFragment.Should().BeFalse();
    }
    [Fact]
    public void Cedar006_Fires_WhenANameOverrideCollidesWithAnInheritedAttribute()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public class Base { [CedarAttribute] public string Name { get; set; } = ""; }
            [CedarRecord]
            public class Ctx : Base
            {
                [CedarAttribute(Name = "Name")] public string Other { get; set; } = "";
            }
            """));
        run.DiagnosticIds.Should().Equal("CEDAR006");
        run.Diagnostics[0].GetMessage().Should().Contain("'Name'").And.Contain("in 'Ctx'");
    }
    [Fact]
    public void Cedar006_Fires_ForTwoBaseClassesThatNameAnAttributeTheSame()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public class Top { [CedarAttribute] public string Id { get; set; } = ""; }
            public class Mid : Top { [CedarAttribute(Name = "Id")] public string Key { get; set; } = ""; }
            [CedarEntity] public class Doc : Mid { }
            """));
        run.DiagnosticIds.Should().Equal("CEDAR006");
        run.Diagnostics[0].GetMessage().Should().Contain("in 'Doc'").And.Contain("declared on 'Mid'");
    }
    [Fact]
    public void Cedar006_DoesNotFire_WhenAnUnmarkedPropertyHidesAMarkedOne()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public class Base { [CedarAttribute] public string Name { get; set; } = ""; }
            [CedarEntity] public class Doc : Base { public new string Name { get; set; } = ""; }
            """));
        run.Diagnostics.Should().BeEmpty();
        run.SchemaJson.Should().Contain("\"Name\"");
    }
    // ---- CEDAR013: base classes that cannot be read -----------------------------------------------------------------
    [Fact]
    public void Cedar013_Fires_ForABaseClassOfAnotherAssemblyWithMarkedProperties()
    {
        var library = Library("public class LibBase { [CedarAttribute] public string FromLib { get; set; } = \"\"; }");
        var run = GeneratorHarness.Run(
            Sources.Bare("[CedarRecord] public class Ctx : LibBase { [CedarAttribute] public string Own { get; set; } = \"\"; }"),
            new[] { library });
        run.DiagnosticIds.Should().Equal("CEDAR013");
        run.Diagnostics[0].Severity.Should().Be(DiagnosticSeverity.Error);
        run.Diagnostics[0].GetMessage().Should().Contain("'Ctx'").And.Contain("'LibBase'").And.Contain("another assembly").And.Contain("not read yet");
        run.HasFragment.Should().BeFalse();
    }
    [Fact]
    public void Cedar013_Fires_WhenOnlyAHigherBaseClassOfAnotherAssemblyHasMarkedProperties()
    {
        var library = Library("public class LibTop { [CedarAttribute] public string FromLib { get; set; } = \"\"; }\npublic class LibMid : LibTop { }");
        var run = GeneratorHarness.Run(
            Sources.Bare("public class LocalBase : LibMid { }\n[CedarEntity] public class Doc : LocalBase { }"),
            new[] { library });
        run.DiagnosticIds.Should().Equal("CEDAR013");
        run.Diagnostics[0].GetMessage().Should().Contain("'Doc'").And.Contain("'LibMid'");
    }
    [Fact]
    public void Cedar013_IsReportedOnTheTypeThatDerives()
    {
        var library = Library("public class LibBase { [CedarAttribute] public string FromLib { get; set; } = \"\"; }");
        var source = Sources.Bare("[CedarEntity] public class Doc : LibBase { }");
        var run = GeneratorHarness.Run(source, new[] { library });
        var span = run.Diagnostics.Single().Location.SourceSpan;
        run.OutputCompilation.SyntaxTrees.Single(t => t.FilePath == run.Diagnostics[0].Location.GetLineSpan().Path)
            .GetText().ToString(span).Should().Be("Doc");
    }
    [Fact]
    public void Cedar013_Fires_ForAnInlineRecordWhoseBaseClassCannotBeRead_WithoutACedar002()
    {
        var library = Library("public class LibBase { [CedarAttribute] public string FromLib { get; set; } = \"\"; }");
        var run = GeneratorHarness.Run(
            Sources.Bare("public class Money : LibBase { [CedarAttribute] public decimal Amount { get; set; } }\n[CedarEntity] public class Doc { [CedarAttribute] public Money Total { get; set; } = new(); }"),
            new[] { library });
        run.DiagnosticIds.Should().Equal("CEDAR013");
        run.Diagnostics[0].GetMessage().Should().Contain("'Money'");
    }
    [Fact]
    public void Cedar013_DoesNotFire_ForABaseClassOfAnotherAssemblyWithoutMarkedProperties()
    {
        var library = Library("public class LibBase { public string Plain { get; set; } = \"\"; }");
        var run = GeneratorHarness.Run(
            Sources.Bare("[CedarEntity] public class Doc : LibBase { [CedarAttribute] public string Own { get; set; } = \"\"; }"),
            new[] { library });
        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
    }
    [Fact]
    public void Cedar013_Fires_ForAGenericBaseClassWithMarkedProperties()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public class Base<T> { [CedarAttribute] public string Shared { get; set; } = ""; public T? Value { get; set; } }
            [CedarEntity] public class Doc : Base<int> { }
            """));
        run.DiagnosticIds.Should().Equal("CEDAR013");
        run.Diagnostics[0].GetMessage().Should().Contain("'Doc'").And.Contain("generic base class");
    }
    [Fact]
    public void Cedar013_DoesNotFire_ForAGenericBaseClassWithoutMarkedProperties()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public class Base<T> { public T? Value { get; set; } }
            [CedarEntity] public class Doc : Base<int> { [CedarAttribute] public string Own { get; set; } = ""; }
            """));
        run.Diagnostics.Should().BeEmpty();
    }
    [Fact]
    public void Cedar013_DoesNotFire_ForAStubWhoseBaseCannotBeRead()
    {
        var library = Library("public class LibBase { [CedarAttribute] public string FromLib { get; set; } = \"\"; }");
        var run = GeneratorHarness.Run(
            Sources.Bare("[CedarExternal(\"Identity::User\")] public sealed class UserRef : LibBase { }\n[CedarEntity(MemberOf = typeof(UserRef))] public class Doc { }"),
            new[] { library });
        run.Diagnostics.Should().BeEmpty();
    }
    // ---- CEDAR004: the From link includes inherited properties ------------------------------------------------------
    [Fact]
    public void Cedar004_ChecksTheInheritedPropertiesAgainstTheModel()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public class Model { public string Id { get; set; } = ""; public int Count { get; set; } }
            public abstract class Base { [CedarAttribute] public string Id { get; set; } = ""; [CedarAttribute] public string Count { get; set; } = ""; }
            [CedarEntity(From = typeof(Model))] public class Doc : Base { }
            """));
        run.DiagnosticIds.Should().Equal("CEDAR004");
        run.Diagnostics[0].GetMessage().Should().Contain("'Count'");
    }
    // ---- typed policies read inherited attributes -------------------------------------------------------------------
    private const string PolicyTypes = """
        public abstract class Stamped
        {
            [CedarAttribute] public string Region { get; set; } = "";
            [CedarAttribute(Name = "client_id")] public string ClientId { get; set; } = "";
            [CedarAttribute(Name = "custom:tier")] public string Tier { get; set; } = "";
            [CedarAttribute] public HashSet<string> Scope { get; set; } = new();
            public string Hidden { get; set; } = "";
        }
        [CedarExternal("Identity::User")] public sealed class UserRef { }
        [CedarEntity] public class Doc : Stamped { [CedarAttribute] public bool Locked { get; set; } }
        [CedarRecord] public class Ctx : Stamped { [CedarAttribute] public bool Mfa { get; set; } }
        [CedarActions(Principal = typeof(UserRef), Resource = typeof(Doc))]
        public static class Acts
        {
            [CedarAction(Context = typeof(Ctx))] public const string Read = "read";
        }
        """;
    private static string PolicyWith(string conditions) => Sources.Bare(PolicyTypes + """
        public static class Policies
        {
            [CedarPolicy]
            public static Policy P => Policy.Permit(principal: p => p.Is<UserRef>(), action: a => a.Equals(Acts.Read), resource: r => r.Is<Doc>())
        """ + conditions + ";\n}\n");
    [Fact]
    public void TypedPolicies_TranslateInheritedAttributesOfAnEntityAndOfAContext()
    {
        var run = GeneratorHarness.Run(PolicyWith(".When<Ctx>((p, r, c) => r.Region == \"eu\" && c.Scope.Contains(\"read\") && c.ClientId == \"app\" && c.Tier == \"gold\" && c.Mfa && !r.Locked)"));
        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        run.PoliciesJson.Should().NotBeNull();
        run.PoliciesJson.Should().Contain("resource.Region == \\\"eu\\\"")
            .And.Contain("context.Scope.contains(\\\"read\\\")")
            .And.Contain("context.client_id == \\\"app\\\"")
            .And.Contain("context[\\\"custom:tier\\\"] == \\\"gold\\\"")
            .And.Contain("context.Mfa");
    }
    [Fact]
    public void TypedPolicies_RejectAnInheritedPropertyThatIsNotMarked()
    {
        var run = GeneratorHarness.Run(PolicyWith(".When((p, r) => r.Hidden == \"x\")"));
        run.DiagnosticIds.Should().Equal("CEDAR010");
        run.Diagnostics[0].GetMessage().Should().Contain("'Hidden'").And.Contain("not marked [CedarAttribute]");
    }
    [Fact]
    public void TypedPolicy_ReadsAnInheritedAttributeThroughAnOverride()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public abstract class Base { [CedarAttribute(Name = "kind")] public virtual string Kind { get; set; } = ""; }
            [CedarEntity] public class Doc : Base { public override string Kind { get; set; } = ""; }
            [CedarActions(Resource = typeof(Doc))] public static class Acts { [CedarAction] public const string Read = "read"; }
            public static class Policies
            {
                [CedarPolicy]
                public static Policy P => Policy.Permit(principal: p => p.Any(), action: a => a.Equals(Acts.Read), resource: r => r.Is<Doc>())
                    .When((p, r) => r.Kind == "x");
            }
            """));
        run.Diagnostics.Should().BeEmpty();
        run.PoliciesJson.Should().Contain("resource.kind == \\\"x\\\"");
    }
    // ---- the schema of a context that shares a base -----------------------------------------------------------------
    [Fact]
    public void ActionContexts_ThatShareABase_EachGetTheSharedAttributes()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public abstract class Common { [CedarAttribute] public string RequestId { get; set; } = ""; }
            [CedarRecord] public class ReadContext : Common { }
            [CedarRecord] public class ApproveContext : Common { [CedarAttribute] public bool Mfa { get; set; } }
            [CedarEntity] public class Doc { }
            [CedarActions(Resource = typeof(Doc))]
            public static class Acts
            {
                [CedarAction(Context = typeof(ReadContext))] public const string Read = "read";
                [CedarAction(Context = typeof(ApproveContext))] public const string Approve = "approve";
            }
            """));
        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        using var document = System.Text.Json.JsonDocument.Parse(run.SchemaJson!);
        var common = document.RootElement.GetProperty("T").GetProperty("commonTypes");
        common.GetProperty("ReadContext").GetProperty("attributes").EnumerateObject().Select(p => p.Name).Should().Equal("RequestId");
        common.GetProperty("ApproveContext").GetProperty("attributes").EnumerateObject().Select(p => p.Name).Should().Equal("Mfa", "RequestId");
    }
    // ---- the recipe in docs/policies/actions.md ---------------------------------------------------------------------
    // The same source as the recipe snippet. The documentation validator compiles the snippet, and this test pins what it generates.
    private const string TokenRecipe = """
        using System.Collections.Generic;
        using Oproto.Cedar;
        [assembly: CedarNamespace("Billing")]
        [CedarExternal("Identity::User")]
        public sealed class UserRef { }
        [CedarEntity]
        public class Invoice { }
        // The claims that the policies read. A plain class that becomes an inline record.
        // Name writes the claim name, because C# cannot use `client_id` or `custom:tenant` as a property name.
        public class AccessTokenClaims
        {
            [CedarAttribute(Name = "scope")] public HashSet<string> Scope { get; set; } = new();
            [CedarAttribute(Name = "client_id")] public string ClientId { get; set; } = "";
            // A claim that the token may not carry is optional.
            [CedarAttribute(Name = "custom:tenant")] public string? Tenant { get; set; }
        }
        // The shared base: every context that derives from it has the attribute `token`.
        public abstract class TokenContext
        {
            [CedarAttribute(Name = "token")] public AccessTokenClaims Token { get; set; } = new();
        }
        [CedarRecord]
        public class ReadContext : TokenContext { }
        [CedarRecord]
        public class ApproveContext : TokenContext
        {
            [CedarAttribute] public bool MfaPresent { get; set; }
        }
        [CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
        public static class InvoiceActions
        {
            [CedarAction(Context = typeof(ReadContext))] public const string Read = "readInvoice";
            [CedarAction(Context = typeof(ApproveContext))] public const string Approve = "approveInvoice";
        }
        public static class InvoicePolicies
        {
            [CedarPolicy]
            public static Policy ReadNeedsScope => Policy.Permit(
                    principal: p => p.Is<UserRef>(),
                    action: a => a.Equals(InvoiceActions.Read),
                    resource: r => r.Is<Invoice>())
                .When<ReadContext>((p, r, c) => c.Token.Scope.Contains("invoices/read"));
            [CedarPolicy]
            public static Policy ApproveNeedsTenantClient => Policy.Permit(
                    principal: p => p.Is<UserRef>(),
                    action: a => a.Equals(InvoiceActions.Approve),
                    resource: r => r.Is<Invoice>())
                .When<ApproveContext>((p, r, c) =>
                    c.MfaPresent
                    && c.Token.ClientId == "billing-app"
                    && Policy.Has(c.Token.Tenant)
                    && c.Token.Tenant == "acme");
        }
        """;
    [Fact]
    public void TokenClaimsRecipe_GeneratesTheSchemaAndStatementsThatTheDocumentationShows()
    {
        var run = GeneratorHarness.Run(TokenRecipe);
        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        using var document = System.Text.Json.JsonDocument.Parse(run.SchemaJson!);
        var common = document.RootElement.GetProperty("Billing").GetProperty("commonTypes");
        foreach (var name in new[] { "ReadContext", "ApproveContext" })
        {
            var token = common.GetProperty(name).GetProperty("attributes").GetProperty("token");
            Sources.Compact(token).Should().Be("{\"type\":\"Record\",\"attributes\":{\"client_id\":{\"type\":\"String\"},"
                + "\"custom:tenant\":{\"type\":\"String\",\"required\":false},\"scope\":{\"type\":\"Set\",\"element\":{\"type\":\"String\"}}}}");
        }
        common.GetProperty("ApproveContext").GetProperty("attributes").EnumerateObject().Select(p => p.Name).Should().Equal("MfaPresent", "token");
        using var policies = System.Text.Json.JsonDocument.Parse(run.PoliciesJson!);
        var statements = policies.RootElement.GetProperty("policies").EnumerateArray().Select(p => p.GetProperty("statement").GetString()).ToList();
        statements.Should().HaveCount(2);
        statements[0].Should().EndWith("when { context.MfaPresent && context.token.client_id == \"billing-app\" && context.token has \"custom:tenant\" && context.token[\"custom:tenant\"] == \"acme\" };");
        statements[1].Should().EndWith("when { context.token.scope.contains(\"invoices/read\") };");
    }
    // ---- incrementality ---------------------------------------------------------------------------------------------
    private static readonly IncrementalStepRunReason[] Reused = { IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged };
    private static string Fragment(GeneratorRunResult result) =>
        result.GeneratedSources.Single(source => source.HintName == "CedarFragment.g.cs").SourceText.ToString();
    // A compilation of two files, and the same compilation after the text of the second file was replaced.
    private static (GeneratorRunResult Result, CSharpCompilation Second) RunWithEditedBase(string derived, string baseOriginal, string baseEdited)
    {
        var files = new[] { ("Derived.cs", derived), ("Base.cs", baseOriginal) };
        var first = GeneratorHarness.CreateCompilation(files);
        var second = first.ReplaceSyntaxTree(first.SyntaxTrees[1], CSharpSyntaxTree.ParseText(baseEdited, GeneratorHarness.DefaultParseOptions, path: "Base.cs"));
        var driver = GeneratorHarness.CreateDriver(trackSteps: true);
        driver = driver.RunGenerators(first);
        driver = driver.RunGenerators(second);
        return (driver.GetRunResult().Results[0], second);
    }
    [Fact]
    public void EditingABaseClassInAnotherFile_RegeneratesTheDerivedRecordAndEntity()
    {
        const string derived = "using Oproto.Cedar;\n[assembly: CedarNamespace(\"T\")]\nnamespace S\n{\n"
            + "[CedarRecord] public class Ctx : Base { [CedarAttribute] public bool Mfa { get; set; } }\n"
            + "[CedarEntity] public class Doc : Base { }\n}\n";
        const string original = "using Oproto.Cedar;\nnamespace S { public abstract class Base { [CedarAttribute] public string Shared { get; set; } = \"\"; } }\n";
        var (result, _) = RunWithEditedBase(derived, original, original.Replace("string Shared", "long Shared"));
        result.TrackedSteps[TrackingNames.Records].SelectMany(s => s.Outputs).Select(o => o.Reason).Should().Contain(IncrementalStepRunReason.Modified);
        result.TrackedSteps[TrackingNames.Entities].SelectMany(s => s.Outputs).Select(o => o.Reason).Should().Contain(IncrementalStepRunReason.Modified);
        result.TrackedSteps[TrackingNames.Fragment].SelectMany(s => s.Outputs).Select(o => o.Reason).Should().Contain(IncrementalStepRunReason.Modified);
        Fragment(result).Should().Contain("Long").And.NotContain("String");
    }
    [Fact]
    public void EditingTheMarkOfABaseProperty_RemovesItFromTheDerivedType()
    {
        const string derived = "using Oproto.Cedar;\n[assembly: CedarNamespace(\"T\")]\nnamespace S { [CedarEntity] public class Doc : Base { [CedarAttribute] public string Own { get; set; } = \"\"; } }\n";
        const string original = "using Oproto.Cedar;\nnamespace S { public abstract class Base { [CedarAttribute] public string Shared { get; set; } = \"\"; } }\n";
        var (result, _) = RunWithEditedBase(derived, original, original.Replace("[CedarAttribute] ", ""));
        Fragment(result).Should().Contain("Own").And.NotContain("Shared");
    }
    [Fact]
    public void EditingABaseClassInAnotherFile_ChangesTheStatementOfATypedPolicy()
    {
        const string derived = "using Oproto.Cedar;\n[assembly: CedarNamespace(\"T\")]\nnamespace S\n{\n"
            + "[CedarEntity] public class Doc : Base { }\n"
            + "[CedarActions(Resource = typeof(Doc))] public static class Acts { [CedarAction] public const string Read = \"read\"; }\n"
            + "public static class Policies { [CedarPolicy] public static Policy P => Policy.Permit(principal: p => p.Any(), action: a => a.Equals(Acts.Read), resource: r => r.Is<Doc>()).When((p, r) => r.Shared == \"x\"); }\n}\n";
        const string original = "using Oproto.Cedar;\nnamespace S { public abstract class Base { [CedarAttribute(Name = \"first\")] public string Shared { get; set; } = \"\"; } }\n";
        var (result, _) = RunWithEditedBase(derived, original, original.Replace("\"first\"", "\"other\""));
        Fragment(result).Should().Contain("resource.other == ").And.NotContain("resource.first");
    }
    [Fact]
    public void AnUnrelatedEditNextToABaseClass_LeavesTheModelsUnchanged()
    {
        const string derived = "using Oproto.Cedar;\n[assembly: CedarNamespace(\"T\")]\nnamespace S { [CedarEntity] public class Doc : Base { } }\n";
        const string original = "using Oproto.Cedar;\nnamespace S { public abstract class Base { [CedarAttribute] public string Shared { get; set; } = \"\"; }\npublic class Util { public int F() => 1; } }\n";
        var (result, _) = RunWithEditedBase(derived, original, original.Replace("=> 1", "=> 2"));
        foreach (var step in new[] { TrackingNames.Entities, TrackingNames.Fragment })
        {
            result.TrackedSteps[step].SelectMany(s => s.Outputs).Select(o => o.Reason).Should().OnlyContain(reason => Reused.Contains(reason), step);
        }
    }
}

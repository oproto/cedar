using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Oproto.Cedar.SourceGenerator.UnitTests;

public class CedarSourceGeneratorTests
{
    [Fact]
    public void GeneratorAssembly_ReferencesNeitherOprotoCedarNorAUlidPackage()
    {
        // The attributes are matched by name, so the analyzer assembly stays free of runtime dependencies.
        var references = typeof(CedarSourceGenerator).Assembly.GetReferencedAssemblies().Select(name => name.Name ?? string.Empty).ToList();

        references.Should().NotContain("Oproto.Cedar");
        references.Should().NotContain(name => name.Contains("Ulid", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void NoCedarTypesAndNoNamespace_EmitsNothingAndReportsNothing()
    {
        var run = GeneratorHarness.Run("public class Sample { }");

        run.Diagnostics.Should().BeEmpty();
        run.Result.GeneratedTrees.Should().BeEmpty();
        run.HasFragment.Should().BeFalse();
        run.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void NamespaceWithoutCedarTypes_EmitsNothingAndReportsNothing()
    {
        var run = GeneratorHarness.Run(Sources.Bare("public class Sample { }"));

        run.Diagnostics.Should().BeEmpty();
        run.HasFragment.Should().BeFalse();
        run.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void CedarEnumAloneDeclaresNoCedarType()
    {
        // An enum with [CedarEnum] is read when a property uses it. It is not a Cedar type, so it needs no namespace.
        var run = GeneratorHarness.Run(Sources.Bare("[CedarEnum(CedarEnumRepresentation.String)] public enum Kind { A }", cedarNamespace: null));

        run.Diagnostics.Should().BeEmpty();
        run.HasFragment.Should().BeFalse();
    }

    [Fact]
    public void MissingNamespace_ReportsErrorAndEmitsNoFragment()
    {
        var run = GeneratorHarness.Run(Sources.Bare("[CedarEntity] public class Invoice { }", cedarNamespace: null));

        run.DiagnosticIds.Should().Equal("CEDAR001");
        run.Diagnostics[0].Severity.Should().Be(DiagnosticSeverity.Error);
        run.HasFragment.Should().BeFalse();
        run.Result.GeneratedTrees.Should().BeEmpty();
    }

    [Fact]
    public void Fragment_ExposesNamespaceSchemaAndExternalsAsConstants()
    {
        var run = GeneratorHarness.Run(Sources.Invoice);

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        run.Namespace.Should().Be("Billing");
        run.SchemaJson.Should().StartWith("{\n  \"Billing\": {");
        run.ExternalsJson.Should().StartWith("{\n  \"formatVersion\": 1,\n  \"assembly\": \"GeneratorInput\",\n  \"namespace\": \"Billing\"");
        run.GeneratedSource.Should().Contain("namespace GeneratorInput.Cedar.Generated\n");
        run.GeneratedNamespace.Should().Be("GeneratorInput.Cedar.Generated");
        run.GeneratedSource.Should().Contain("internal static class CedarFragment");
        run.GeneratedSource.Should().Contain("public const string SchemaJson = @\"");
    }

    [Fact]
    public void Output_UsesNewlinesOnlyAndNoTrailingNewline()
    {
        var run = GeneratorHarness.Run(Sources.Invoice);

        run.CompilationErrors.Should().BeEmpty();
        run.SchemaJson.Should().NotContain("\r");
        run.SchemaJson.Should().NotEndWith("\n");
        run.ExternalsJson.Should().NotContain("\r");
        run.ExternalsJson.Should().NotEndWith("\n");
    }

    [Fact]
    public void GeneratedCode_CompilesForAnOldLanguageVersion()
    {
        // Verbatim literals and a block-scoped namespace, so the fragment compiles whatever LangVersion the consumer uses.
        var compilation = GeneratorHarness.CreateCompilation(
            """
            using Oproto.Cedar;
            [assembly: CedarNamespace("Old")]
            [CedarEntity] public class Thing { [CedarAttribute] public string Name { get; set; } }
            """,
            parseOptions: new CSharpParseOptions(LanguageVersion.CSharp7_3),
            nullable: false);

        var run = GeneratorHarness.Run(compilation);

        run.Diagnostics.Should().BeEmpty();
        run.HasFragment.Should().BeTrue();
        run.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void MemberOfTypes_AppearsOnTheChildOnly()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarEntity] public class Tenant { [CedarAttribute] public string Name { get; set; } = ""; }
            [CedarEntity(MemberOf = typeof(Tenant))] public class Invoice { [CedarAttribute] public string Number { get; set; } = ""; }
            """, "Billing"));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        using var document = JsonDocument.Parse(run.SchemaJson!);
        var entityTypes = document.RootElement.GetProperty("Billing").GetProperty("entityTypes");
        entityTypes.GetProperty("Invoice").GetProperty("memberOfTypes").EnumerateArray().Select(e => e.GetString())
            .Should().Equal("Billing::Tenant");
        entityTypes.GetProperty("Tenant").TryGetProperty("memberOfTypes", out _).Should().BeFalse();
    }

    [Fact]
    public void Stub_IsAReferenceOnly_NeverAnEntityType()
    {
        var run = GeneratorHarness.Run(Sources.Invoice);

        run.CompilationErrors.Should().BeEmpty();
        using var schema = JsonDocument.Parse(run.SchemaJson!);
        var entityTypes = schema.RootElement.GetProperty("Billing").GetProperty("entityTypes");
        entityTypes.EnumerateObject().Select(p => p.Name).Should().Equal("Invoice");
        entityTypes.GetProperty("Invoice").GetProperty("memberOfTypes").EnumerateArray().Select(e => e.GetString())
            .Should().Equal("Identity::Tenant");

        // The stub, with its shape, is in the externals file.
        using var externals = JsonDocument.Parse(run.ExternalsJson!);
        var externalTypes = externals.RootElement.GetProperty("externalTypes");
        externalTypes.GetArrayLength().Should().Be(1);
        externalTypes[0].GetProperty("name").GetString().Should().Be("Identity::Tenant");
        Sources.Compact(externalTypes[0].GetProperty("attributes").GetProperty("Plan")).Should().Be("{\"type\":\"String\"}");
    }

    [Fact]
    public void StringFormMemberOf_IsListedAsExternalWhenNoStubNamesIt()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarExternal("Identity::Tenant")] public sealed class TenantRef { }
            [CedarEntity(MemberOf = typeof(TenantRef))] public class A { }
            [CedarEntity(MemberOf = "Identity::Tenant")] public class B { }
            [CedarEntity(MemberOf = "Org::Team")] public class C { }
            [CedarEntity(MemberOf = "Org::Team")] public class D { }
            """));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        using var externals = JsonDocument.Parse(run.ExternalsJson!);
        externals.RootElement.GetProperty("externalTypes").EnumerateArray()
            .Select(e => e.GetProperty("name").GetString())
            .Should().Equal("Identity::Tenant", "Org::Team");
    }

    [Fact]
    public void OnlyStubsAndANamespace_EmitsAFragmentWithEmptyEntityTypes()
    {
        var run = GeneratorHarness.Run(Sources.Bare("[CedarExternal(\"Identity::Tenant\")] public sealed class TenantRef { }", "Billing"));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        run.SchemaJson.Should().Be("{\n  \"Billing\": {\n    \"entityTypes\": {},\n    \"actions\": {}\n  }\n}");
        run.ExternalsJson.Should().Contain("\"Identity::Tenant\"");
    }

    [Fact]
    public void CommonTypes_AreOmittedWhenNoRecordIsDeclared()
    {
        var run = GeneratorHarness.Run(Sources.Bare("[CedarEntity] public class Thing { }"));

        run.CompilationErrors.Should().BeEmpty();
        using var document = JsonDocument.Parse(run.SchemaJson!);
        document.RootElement.GetProperty("T").TryGetProperty("commonTypes", out _).Should().BeFalse();
        document.RootElement.GetProperty("T").GetProperty("actions").EnumerateObject().Should().BeEmpty();
    }

    [Fact]
    public void EmptyNamespace_IsAcceptedAndNamesAreUnqualified()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarRecord] public class Address { [CedarAttribute] public string City { get; set; } = ""; }
            [CedarEntity] public class Customer { }
            [CedarEntity(MemberOf = typeof(Customer))] public class Order { [CedarAttribute] public Address Ship { get; set; } = new(); [CedarAttribute] public Customer Buyer { get; set; } = new(); }
            """, ""));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        run.Namespace.Should().Be("");
        using var document = JsonDocument.Parse(run.SchemaJson!);
        var ns = document.RootElement.GetProperty("");
        var order = ns.GetProperty("entityTypes").GetProperty("Order");
        order.GetProperty("memberOfTypes").EnumerateArray().Select(e => e.GetString()).Should().Equal("Customer");
        var attributes = order.GetProperty("shape").GetProperty("attributes");
        Sources.Compact(attributes.GetProperty("Ship")).Should().Be("{\"type\":\"Address\"}");
        Sources.Compact(attributes.GetProperty("Buyer")).Should().Be("{\"type\":\"Entity\",\"name\":\"Customer\"}");
    }

    [Fact]
    public void ErrorDiagnostic_SuppressesTheFragmentEvenWhenOtherTypesAreValid()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarEntity] public class Good { [CedarAttribute] public string Name { get; set; } = ""; }
            [CedarEntity] public class Bad { [CedarAttribute] public double Weight { get; set; } }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR002");
        run.HasFragment.Should().BeFalse();
        run.Result.GeneratedTrees.Should().BeEmpty();
    }

    [Fact]
    public void Properties_AreOptIn_DeclaredOrInheritedWithTheAttribute_AndInstanceOnly()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public class Base { [CedarAttribute] public string Inherited { get; set; } = ""; }
            [CedarEntity]
            public class Derived : Base
            {
                [CedarAttribute] public string Marked { get; set; } = "";
                public string NotMarked { get; set; } = "";
                [CedarAttribute] public static string Static { get; set; } = "";
            }
            """));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        Sources.EntityAttribute(run.SchemaJson!, "T", "Derived", "Marked").Should().Be("{\"type\":\"String\"}");
        using var document = JsonDocument.Parse(run.SchemaJson!);
        document.RootElement.GetProperty("T").GetProperty("entityTypes").GetProperty("Derived")
            .GetProperty("shape").GetProperty("attributes").EnumerateObject().Select(p => p.Name)
            .Should().Equal("Inherited", "Marked");
    }

    [Fact]
    public void AttributeName_DefaultsToThePropertyNameVerbatimAndNameOverridesIt()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarEntity]
            public class Thing
            {
                [CedarAttribute] public string FirstName { get; set; } = "";
                [CedarAttribute(Name = "last_name")] public string LastName { get; set; } = "";
            }
            """));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        using var document = JsonDocument.Parse(run.SchemaJson!);
        document.RootElement.GetProperty("T").GetProperty("entityTypes").GetProperty("Thing")
            .GetProperty("shape").GetProperty("attributes").EnumerateObject().Select(p => p.Name)
            .Should().Equal("FirstName", "last_name");
    }

    [Fact]
    public void StructsAndRecords_CanBeEntities()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarEntity] public struct Point { [CedarAttribute] public long X { get; set; } }
            [CedarEntity] public record Person([property: CedarAttribute] string Name, int Ignored);
            """));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        using var document = JsonDocument.Parse(run.SchemaJson!);
        var entityTypes = document.RootElement.GetProperty("T").GetProperty("entityTypes");
        entityTypes.EnumerateObject().Select(p => p.Name).Should().Equal("Person", "Point");
        entityTypes.GetProperty("Person").GetProperty("shape").GetProperty("attributes").EnumerateObject().Select(p => p.Name)
            .Should().Equal("Name");
    }

    [Fact]
    public void NamespaceWithQuotesAndBackslashes_RoundTripsThroughTheLiteralAndTheJson()
    {
        // Passed through verbatim: the C# verbatim literal doubles the quotes and the JSON writer escapes both characters.
        var run = GeneratorHarness.Run(Sources.Bare("[CedarEntity] public class Thing { }", "A\\\"B\\\\C"));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        run.Namespace.Should().Be("A\"B\\C");
        using var document = JsonDocument.Parse(run.SchemaJson!);
        document.RootElement.EnumerateObject().Select(p => p.Name).Should().Equal("A\"B\\C");
        using var externals = JsonDocument.Parse(run.ExternalsJson!);
        externals.RootElement.GetProperty("namespace").GetString().Should().Be("A\"B\\C");
    }

    [Theory]
    [InlineData("[CedarExternal] public class A { }")]
    [InlineData("[CedarExternal(null)] public class A { }")]
    [InlineData("[CedarEnum] public enum E { A }")]
    [InlineData("[CedarEntity] public interface I { }")]
    [InlineData("[CedarEntity] public enum E { A }")]
    [InlineData("[CedarEntity(MemberOf = typeof(Undefined))] public class A { }")]
    [InlineData("[CedarEntity(From = typeof(Undefined))] public class A { [CedarAttribute] public string P { get; set; } }")]
    [InlineData("[CedarEntity] public class A { } [CedarEntity] public class A { }")]
    [InlineData("[CedarEntity] public class A<T> { [CedarAttribute] public T Value { get; set; } = default!; }")]
    [InlineData("[CedarEntity] public class A { [CedarAttribute] public Undefined P { get; set; } }")]
    [InlineData("[CedarEntity] public class A { [CedarAttribute] public int this[int i] => i; }")]
    [InlineData("[CedarEntity] public class A { [CedarAttribute(Name = null)] public string P { get; set; } = \"\"; }")]
    [InlineData("[CedarEntity] public class A { [CedarAttribute(Type = (CedarType)99)] public string P { get; set; } = \"\"; }")]
    [InlineData("[CedarEntity] public class A { [CedarAttribute] public dynamic P { get; set; } = null!; }")]
    [InlineData("[CedarEntity] public class A { [CedarAttribute] public Action P { get; set; } = null!; }")]
    [InlineData("[CedarEntity] public class A { [CedarAttribute] public IEnumerable<IEnumerable<A>> P { get; set; } = null!; }")]
    [InlineData("[CedarEntity] public class A : IEnumerable<int>, IEnumerable<string> { [CedarAttribute] public A Self { get; set; } = null!; public IEnumerator<int> GetEnumerator() => null!; IEnumerator<string> IEnumerable<string>.GetEnumerator() => null!; System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => null!; }")]
    [InlineData("[CedarEntity] public partial class A { } public partial class A { [CedarAttribute] public string P { get; set; } = \"\"; }")]
    [InlineData("public class Outer { [CedarEntity] public class Inner { [CedarAttribute] public string P { get; set; } = \"\"; } }")]
    public void MalformedOrUnusualInput_NeverCrashesTheGenerator(string declaration)
    {
        var run = GeneratorHarness.Run(Sources.Bare(declaration));

        run.GeneratorException.Should().BeNull();
        run.DiagnosticIds.Should().NotContain("CS8785");
    }

    [Theory]
    [InlineData("[assembly: CedarNamespace]")]
    [InlineData("[assembly: CedarNamespace(null)]")]
    [InlineData("[assembly: CedarNamespace(42)]")]
    public void MalformedNamespaceAttribute_NeverCrashesTheGenerator(string attribute)
    {
        var run = GeneratorHarness.Run("using Oproto.Cedar;\n" + attribute + "\n[CedarEntity] public class A { }");

        run.GeneratorException.Should().BeNull();
        run.DiagnosticIds.Should().Equal("CEDAR001");
    }

    [Fact]
    public void NestedEntity_UsesItsSimpleName()
    {
        var run = GeneratorHarness.Run(Sources.Bare("public class Outer { [CedarEntity] public class Inner { [CedarAttribute] public string P { get; set; } = \"\"; } }"));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        Sources.EntityAttribute(run.SchemaJson!, "T", "Inner", "P").Should().Be("{\"type\":\"String\"}");
    }

    [Fact]
    public void PartialEntity_ReadsPropertiesFromEveryPart()
    {
        var run = GeneratorHarness.Run(Sources.Bare("[CedarEntity] public partial class A { [CedarAttribute] public string First { get; set; } = \"\"; } public partial class A { [CedarAttribute] public string Second { get; set; } = \"\"; }"));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        using var document = JsonDocument.Parse(run.SchemaJson!);
        document.RootElement.GetProperty("T").GetProperty("entityTypes").GetProperty("A")
            .GetProperty("shape").GetProperty("attributes").EnumerateObject().Select(p => p.Name)
            .Should().Equal("First", "Second");
    }

    [Fact]
    public void MemberOfAndReferences_ResolveAcrossFiles()
    {
        var run = GeneratorHarness.Run(new[]
        {
            "using Oproto.Cedar;\n[assembly: CedarNamespace(\"T\")]\n[CedarEntity(MemberOf = typeof(TenantRef))] public class Invoice { [CedarAttribute] public TenantRef Owner { get; set; } = new(); [CedarAttribute] public Kind K { get; set; } }",
            "using Oproto.Cedar;\n[CedarExternal(\"Identity::Tenant\")] public sealed class TenantRef { }",
            "using Oproto.Cedar;\n[CedarEnum(CedarEnumRepresentation.Long)] public enum Kind { A = 1 }",
        });

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        Sources.EntityAttribute(run.SchemaJson!, "T", "Invoice", "Owner").Should().Be("{\"type\":\"Entity\",\"name\":\"Identity::Tenant\"}");
        Sources.EntityAttribute(run.SchemaJson!, "T", "Invoice", "K").Should().Be("{\"type\":\"Long\"}");
    }

    [Fact]
    public void Output_DoesNotDependOnTheOrderOfTheFiles()
    {
        const string usings = "using Oproto.Cedar;\n";
        const string namespaceAttribute = "[assembly: CedarNamespace(\"T\")]\n";
        const string zebra = "[CedarEntity] public class Zebra { [CedarAttribute] public string Z { get; set; } = \"\"; }";
        const string apple = "[CedarEntity] public class Apple { [CedarAttribute] public string A { get; set; } = \"\"; [CedarAttribute] public string B { get; set; } = \"\"; }";

        var forward = GeneratorHarness.Run(new[] { usings + namespaceAttribute + zebra, usings + apple });
        var reverse = GeneratorHarness.Run(new[] { usings + namespaceAttribute + apple, usings + zebra });

        forward.Diagnostics.Should().BeEmpty();
        forward.CompilationErrors.Should().BeEmpty();
        reverse.CompilationErrors.Should().BeEmpty();
        forward.SchemaJson.Should().NotBeNull();
        forward.SchemaJson.Should().Be(reverse.SchemaJson);
        forward.ExternalsJson.Should().Be(reverse.ExternalsJson);
    }
}

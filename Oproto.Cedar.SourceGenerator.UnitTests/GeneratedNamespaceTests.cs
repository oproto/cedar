using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Oproto.Cedar.SourceGenerator.Model;

namespace Oproto.Cedar.SourceGenerator.UnitTests;

/// <summary>
/// The generated classes CedarFragment, CedarActionNames and CedarTypeNames are in the namespace
/// &lt;AssemblyName&gt;.Cedar.Generated, or in the one that the MSBuild property CedarGeneratedNamespace names.
/// </summary>
public class GeneratedNamespaceTests
{
    private const string OneOfEach = """
        using Oproto.Cedar;
        [assembly: CedarNamespace("Billing")]

        [CedarEntity]
        public class Invoice { [CedarAttribute] public string Number { get; set; } = ""; }

        [CedarActions(Resource = typeof(Invoice))]
        public static class InvoiceActions
        {
            [CedarAction] public const string Read = "readInvoice";
        }
        """;

    private static GeneratorRun RunAs(string assemblyName, string source = OneOfEach) =>
        GeneratorHarness.Run(GeneratorHarness.CreateCompilation(source, assemblyName));

    private static IReadOnlyDictionary<string, string> Property(string value) =>
        new Dictionary<string, string> { [GeneratedNamespaceRules.PropertyName] = value };

    // ---- the rule --------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("Billing", "Billing.Cedar.Generated")]
    [InlineData("Platform.Api", "Platform.Api.Cedar.Generated")]
    [InlineData("Oproto.Shared.Platform", "Oproto.Shared.Platform.Cedar.Generated")]
    [InlineData("Oproto.Cedar", "Oproto.Cedar.Cedar.Generated")]
    [InlineData("My-App", "My_App.Cedar.Generated")]
    [InlineData("My-App.Api-V2", "My_App.Api_V2.Cedar.Generated")]
    [InlineData("My App", "My_App.Cedar.Generated")]
    [InlineData("a+b", "a_b.Cedar.Generated")]
    [InlineData("a@b", "a_b.Cedar.Generated")]
    [InlineData("1st", "_1st.Cedar.Generated")]
    [InlineData("App.2", "App._2.Cedar.Generated")]
    [InlineData("2.App", "_2.App.Cedar.Generated")]
    [InlineData("Acme.3D.Models", "Acme._3D.Models.Cedar.Generated")]
    [InlineData("-lead", "_lead.Cedar.Generated")]
    [InlineData("_under", "_under.Cedar.Generated")]
    [InlineData("a..b", "a._.b.Cedar.Generated")]
    [InlineData(".a", "_.a.Cedar.Generated")]
    [InlineData("a.", "a._.Cedar.Generated")]
    [InlineData("class", "_class.Cedar.Generated")]
    [InlineData("Foo.namespace.Bar", "Foo._namespace.Bar.Cedar.Generated")]
    [InlineData("DocsHarness.default", "DocsHarness._default.Cedar.Generated")]
    [InlineData("var", "var.Cedar.Generated")]
    [InlineData("Café.Straße", "Café.Straße.Cedar.Generated")]
    [InlineData("中文.应用", "中文.应用.Cedar.Generated")]
    public void Default_SanitizesTheAssemblyName(string assemblyName, string expected) =>
        GeneratedNamespaceRules.Default(assemblyName).Should().Be(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Default_FallsBackToAFixedNameWithoutAnAssemblyName(string? assemblyName) =>
        GeneratedNamespaceRules.Default(assemblyName).Should().Be("Cedar.Generated");

    [Theory]
    [InlineData("Billing")]
    [InlineData("Billing.Cedar.Generated")]
    [InlineData("_x.Y2")]
    [InlineData("Café.Straße")]
    public void IsValidNamespace_AcceptsDottedIdentifiers(string value) =>
        GeneratedNamespaceRules.IsValidNamespace(value).Should().BeTrue();

    [Theory]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("a..b")]
    [InlineData(".a")]
    [InlineData("a.")]
    [InlineData("1a")]
    [InlineData("a.1b")]
    [InlineData("a-b")]
    [InlineData("a b")]
    [InlineData("a::b")]
    [InlineData("global::a")]
    [InlineData("@class")]
    [InlineData("a.class")]
    [InlineData("namespace")]
    [InlineData("a.b;")]
    public void IsValidNamespace_RejectsEverythingElse(string value) =>
        GeneratedNamespaceRules.IsValidNamespace(value).Should().BeFalse();

    [Theory]
    [InlineData("Billing")]
    [InlineData("My-App")]
    [InlineData("1st.App")]
    [InlineData("class")]
    [InlineData("Foo.namespace.Bar")]
    [InlineData("a..b")]
    [InlineData("My App.Api")]
    [InlineData("-")]
    public void Default_IsAlwaysAValidNamespace(string assemblyName) =>
        GeneratedNamespaceRules.IsValidNamespace(GeneratedNamespaceRules.Default(assemblyName)).Should().BeTrue();

    // ---- what the generator emits ----------------------------------------------------------------------------------

    [Theory]
    [InlineData("Platform", "Platform.Cedar.Generated")]
    [InlineData("Platform.Api", "Platform.Api.Cedar.Generated")]
    [InlineData("My-App", "My_App.Cedar.Generated")]
    [InlineData("1st.App", "_1st.App.Cedar.Generated")]
    [InlineData("Foo.namespace.Bar", "Foo._namespace.Bar.Cedar.Generated")]
    public void ThreeClasses_AreInTheNamespaceOfTheAssembly_AndTheCodeCompiles(string assemblyName, string expected)
    {
        var run = RunAs(assemblyName);

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        run.GeneratedNamespace.Should().Be(expected);
        foreach (var source in new[] { run.GeneratedSource, run.ActionNamesSource, run.TypeNamesSource })
        {
            source.Should().NotBeNull();
            source.Should().Contain("namespace " + expected + "\n");
        }

        run.GeneratedType("CedarFragment").Should().NotBeNull();
        run.GeneratedType("CedarActionNames+InvoiceActions").Should().NotBeNull();
        run.GeneratedType("CedarTypeNames").Should().NotBeNull();
        run.OutputCompilation.GetTypeByMetadataName("Oproto.Cedar.Generated.CedarFragment").Should().BeNull();
    }

    [Fact]
    public void WithoutAnAssemblyName_TheFixedFallbackNamespaceIsUsed()
    {
        var compilation = CSharpCompilation.Create(
            assemblyName: null,
            syntaxTrees: GeneratorHarness.CreateCompilation(OneOfEach).SyntaxTrees,
            references: GeneratorHarness.CreateCompilation(OneOfEach).References,
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        var run = GeneratorHarness.Run(compilation);

        run.GeneratedNamespace.Should().Be("Cedar.Generated");
    }

    // ---- the override ----------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("Billing.Generated")]
    [InlineData("Oproto.Cedar.Generated")]
    [InlineData("Single")]
    public void Override_ReplacesTheDefaultForAllThreeClasses(string value)
    {
        var run = GeneratorHarness.Run(OneOfEach, Property(value));

        run.Diagnostics.Should().BeEmpty();
        run.GeneratedNamespace.Should().Be(value);
        foreach (var source in new[] { run.GeneratedSource, run.ActionNamesSource, run.TypeNamesSource })
        {
            source.Should().Contain("namespace " + value + "\n");
        }

        run.GeneratedType("CedarActionNames+InvoiceActions").Should().NotBeNull();
        run.GeneratedType("CedarTypeNames").Should().NotBeNull();
    }

    [Fact]
    public void Override_IsTrimmed()
    {
        var run = GeneratorHarness.Run(OneOfEach, Property("  Custom.Name \t"));

        run.Diagnostics.Should().BeEmpty();
        run.GeneratedNamespace.Should().Be("Custom.Name");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyOverride_MeansTheDefault(string value)
    {
        var run = GeneratorHarness.Run(OneOfEach, Property(value));

        run.Diagnostics.Should().BeEmpty();
        run.GeneratedNamespace.Should().Be("GeneratorInput.Cedar.Generated");
    }

    [Theory]
    [InlineData("a..b")]
    [InlineData("1abc")]
    [InlineData("My-App")]
    [InlineData("My App")]
    [InlineData("a.class")]
    [InlineData("namespace")]
    [InlineData("global::X")]
    [InlineData("@x")]
    [InlineData(".x")]
    [InlineData("x.")]
    public void InvalidOverride_IsCedar014_AndEmitsNothing(string value)
    {
        var run = GeneratorHarness.Run(OneOfEach, Property(value));

        run.DiagnosticIds.Should().Equal("CEDAR014");
        var diagnostic = run.Diagnostics.Single();
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostic.GetMessage().Should().Contain("'" + value + "'").And.Contain("CedarGeneratedNamespace");
        run.HasFragment.Should().BeFalse();
        run.ActionNamesSource.Should().BeNull();
        run.TypeNamesSource.Should().BeNull();
        run.GeneratorException.Should().BeNull();
    }

    [Fact]
    public void InvalidOverride_IsReportedTogetherWithTheOtherProblemsOfTheProject()
    {
        // No [CedarNamespace]: CEDAR001. Both are found in one build.
        var source = "using Oproto.Cedar;\n[CedarEntity] public class Invoice { }\n";

        var run = GeneratorHarness.Run(source, Property("1x"));

        run.DiagnosticIds.Should().BeEquivalentTo("CEDAR001", "CEDAR014");
    }

    [Fact]
    public void InvalidOverride_WithoutCedarTypes_IsQuiet()
    {
        var run = GeneratorHarness.Run("public class Plain { }", Property("1x"));

        run.Diagnostics.Should().BeEmpty();
        run.HasFragment.Should().BeFalse();
    }

    // ---- the reproduction of the issue, without MSBuild -----------------------------------------------------------

    [Fact]
    public void TwoAssemblies_CanBothBeUsedByAProjectThatSeesTheirInternals()
    {
        static string Library(string actionName) => $$"""
            using Oproto.Cedar;
            using System.Runtime.CompilerServices;
            [assembly: CedarNamespace("Oproto")]
            [assembly: InternalsVisibleTo("Tests")]

            [CedarEntity]
            public class Thing { [CedarAttribute] public string Name { get; set; } = ""; }

            [CedarActions(Resource = typeof(Thing))]
            public static class Acts
            {
                [CedarAction] public const string Do = "{{actionName}}";
            }
            """;

        var platform = GeneratorHarness.Run(GeneratorHarness.CreateCompilation(Library("platformAction"), "Platform"));
        var tenants = GeneratorHarness.Run(GeneratorHarness.CreateCompilation(Library("tenantsAction"), "Tenants"));
        platform.Diagnostics.Should().BeEmpty();
        tenants.Diagnostics.Should().BeEmpty();

        const string consumer = """
            using Oproto.Cedar;
            public static class X
            {
                public const string PlatformType = Platform.Cedar.Generated.CedarTypeNames.ActionType;
                public const string TenantsType = Tenants.Cedar.Generated.CedarTypeNames.ActionType;
                public const string PlatformAction = Platform.Cedar.Generated.CedarActionNames.Acts.Do;
                public const string TenantsAction = Tenants.Cedar.Generated.CedarActionNames.Acts.Do;
                public const string PlatformNamespace = Platform.Cedar.Generated.CedarFragment.Namespace;
                public const string TenantsNamespace = Tenants.Cedar.Generated.CedarFragment.Namespace;
            }
            """;
        var references = new[]
        {
            GeneratorHarness.EmitReference((CSharpCompilation)platform.OutputCompilation),
            GeneratorHarness.EmitReference((CSharpCompilation)tenants.OutputCompilation),
        };

        var tests = GeneratorHarness.CreateCompilation(consumer, "Tests", extraReferences: references);

        tests.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        var type = tests.GetTypeByMetadataName("X")!;
        string Value(string name) => (string)type.GetMembers(name).OfType<IFieldSymbol>().Single().ConstantValue!;
        Value("PlatformAction").Should().Be("platformAction");
        Value("TenantsAction").Should().Be("tenantsAction");
        Value("PlatformType").Should().Be("Oproto::Action");
        Value("TenantsNamespace").Should().Be("Oproto");
    }
}

using Microsoft.CodeAnalysis;
using Oproto.Cedar.SourceGenerator.Diagnostics;

namespace Oproto.Cedar.SourceGenerator.UnitTests;

/// <summary>For each of CEDAR001 to CEDAR013: cases that fire it and cases that do not.</summary>
public class DiagnosticTests
{
    // A library that the project under test references. Its Cedar types are in another assembly, so they are not read.
    private static MetadataReference Library(string source) =>
        GeneratorHarness.CreateCompilation("using Oproto.Cedar;\n" + source, assemblyName: "Library").ToMetadataReference();

    // The source text that a diagnostic points at.
    private static string SpanText(GeneratorRun run, Diagnostic diagnostic)
    {
        var path = diagnostic.Location.GetLineSpan().Path;
        var tree = run.OutputCompilation.SyntaxTrees.Single(t => t.FilePath == path);
        return tree.GetText().ToString(diagnostic.Location.SourceSpan);
    }

    [Fact]
    public void AllDescriptors_AreErrorsWithAHelpLink()
    {
        var descriptors = new[]
        {
            Descriptors.MissingNamespace,
            Descriptors.UnsupportedType,
            Descriptors.EnumRepresentationMissing,
            Descriptors.FromLinkMismatch,
            Descriptors.InvalidMemberOf,
            Descriptors.DuplicateName,
            Descriptors.NoCedarProperties,
            Descriptors.InvalidAction,
            Descriptors.UnsupportedPolicy,
            Descriptors.PolicyAttributeUnavailable,
            Descriptors.PolicyTypeInvalid,
            Descriptors.ActionNotDeclared,
            Descriptors.BaseClassUnreadable,
        };

        descriptors.Select(d => d.Id).Should().Equal(
            "CEDAR001", "CEDAR002", "CEDAR003", "CEDAR004", "CEDAR005", "CEDAR006", "CEDAR007", "CEDAR008", "CEDAR009", "CEDAR010", "CEDAR011", "CEDAR012", "CEDAR013");
        foreach (var descriptor in descriptors)
        {
            descriptor.DefaultSeverity.Should().Be(DiagnosticSeverity.Error);
            descriptor.Category.Should().Be("Oproto.Cedar");
            descriptor.HelpLinkUri.Should().EndWith("docs/schema/diagnostics.md#" + descriptor.Id.ToLowerInvariant());
        }
    }

    // ---- CEDAR001 MissingNamespace ----------------------------------------------------------------------------

    [Theory]
    [InlineData("[CedarEntity] public class Invoice { }")]
    [InlineData("[CedarRecord] public class Address { }")]
    [InlineData("[CedarExternal(\"Identity::Tenant\")] public sealed class TenantRef { }")]
    public void Cedar001_Fires_ForEveryKindOfCedarType_WithoutANamespace(string declaration)
    {
        var run = GeneratorHarness.Run(Sources.Bare(declaration, cedarNamespace: null));

        run.DiagnosticIds.Should().Equal("CEDAR001");
        run.Diagnostics[0].Severity.Should().Be(DiagnosticSeverity.Error);
        run.HasFragment.Should().BeFalse();
    }

    [Fact]
    public void Cedar001_IsReportedOncePerProject_OnTheFirstTypeByFilePathThenPosition()
    {
        var compilation = GeneratorHarness.CreateCompilation(new[]
        {
            ("B.cs", "using Oproto.Cedar;\n[CedarEntity] public class InB { }"),
            ("A.cs", "using Oproto.Cedar;\n\n[CedarRecord] public class FirstInA { }\n[CedarEntity] public class SecondInA { }"),
        });

        var run = GeneratorHarness.Run(compilation);

        run.DiagnosticIds.Should().Equal("CEDAR001");
        run.Diagnostics[0].Location.GetLineSpan().Path.Should().Be("A.cs");
        SpanText(run, run.Diagnostics[0]).Should().Be("FirstInA");
    }

    [Fact]
    public void Cedar001_DoesNotFire_WhenTheNamespaceIsDeclared()
    {
        var run = GeneratorHarness.Run(Sources.Bare("[CedarEntity] public class Invoice { }", "Billing"));

        run.Diagnostics.Should().BeEmpty();
        run.HasFragment.Should().BeTrue();
        run.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void Cedar001_DoesNotFire_WhenNoCedarTypeIsDeclared()
    {
        var run = GeneratorHarness.Run(Sources.Bare("public class Plain { }", cedarNamespace: null));

        run.Diagnostics.Should().BeEmpty();
        run.HasFragment.Should().BeFalse();
    }

    // ---- CEDAR002 UnsupportedType -----------------------------------------------------------------------------

    [Theory]
    [InlineData("ulong")]
    [InlineData("float")]
    [InlineData("double")]
    [InlineData("sbyte")]
    [InlineData("ushort")]
    [InlineData("nint")]
    [InlineData("object")]
    [InlineData("TimeOnly")]
    [InlineData("Uri")]
    [InlineData("Dictionary<string, int>")]
    [InlineData("IReadOnlyDictionary<string, int>")]
    [InlineData("List<double>")]
    [InlineData("double[]")]
    [InlineData("int[,]")]
    [InlineData("(int, int)")]
    public void Cedar002_Fires_ForATypeThatIsNotInTheTable(string type)
    {
        var run = GeneratorHarness.Run(Sources.Subject("[CedarAttribute] public " + type + " P { get; set; } = default!;"));

        run.DiagnosticIds.Should().Equal("CEDAR002");
        run.Diagnostics[0].Severity.Should().Be(DiagnosticSeverity.Error);
        run.Diagnostics[0].GetMessage().Should().Contain("'P'");
        SpanText(run, run.Diagnostics[0]).Should().Be("P");
        run.HasFragment.Should().BeFalse();
    }

    [Fact]
    public void Cedar002_ExplainsWhyUlongDoubleAndFloatAreRejected()
    {
        var run = GeneratorHarness.Run(Sources.Subject("""
            [CedarAttribute] public ulong A { get; set; }
            [CedarAttribute] public double B { get; set; }
            [CedarAttribute] public float C { get; set; }
            [CedarAttribute] public Dictionary<string, int> D { get; set; } = new();
            """));

        run.DiagnosticIds.Should().Equal("CEDAR002", "CEDAR002", "CEDAR002", "CEDAR002");
        var messages = run.Diagnostics.Select(d => d.GetMessage()).ToList();
        messages[0].Should().Contain("'ulong'").And.Contain("overflow Long");
        messages[1].Should().Contain("'double'").And.Contain("no floating point");
        messages[2].Should().Contain("'float'").And.Contain("no floating point");
        messages[3].Should().Contain("dictionary");
    }

    [Theory]
    [InlineData("string")]
    [InlineData("long")]
    [InlineData("decimal")]
    [InlineData("List<string>")]
    [InlineData("Color")]
    public void Cedar002_DoesNotFire_ForATypeThatIsInTheTable(string type)
    {
        var run = GeneratorHarness.Run(Sources.Subject("[CedarAttribute] public " + type + " P { get; set; } = default!;"));

        run.Diagnostics.Should().BeEmpty();
        run.HasFragment.Should().BeTrue();
        run.CompilationErrors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("ulong")]
    [InlineData("double")]
    [InlineData("Dictionary<string, int>")]
    public void Cedar002_DoesNotFire_WhenTheTypeIsOverridden(string type)
    {
        var run = GeneratorHarness.Run(Sources.Subject("[CedarAttribute(Type = CedarType.Long)] public " + type + " P { get; set; } = default!;"));

        run.Diagnostics.Should().BeEmpty();
        run.HasFragment.Should().BeTrue();
        run.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void Cedar002_Fires_ForARecursiveInlineRecord_OnThePropertyThatClosesTheCycle()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarEntity] public class Folder { [CedarAttribute] public Node Head { get; set; } = new(); }
            public class Node { [CedarAttribute] public Node? Next { get; set; } }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR002");
        SpanText(run, run.Diagnostics[0]).Should().Be("Next");
        run.Diagnostics[0].GetMessage().Should().Contain("recursive");
    }

    [Fact]
    public void Cedar002_Fires_ForACollectionThatContainsItself_InsteadOfOverflowingTheStack()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarEntity] public class Folder { [CedarAttribute] public Tree Root { get; set; } = new(); }
            public class Tree : IEnumerable<Tree>
            {
                public IEnumerator<Tree> GetEnumerator() => throw new NotImplementedException();
                System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
            }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR002");
        SpanText(run, run.Diagnostics[0]).Should().Be("Root");
        run.Diagnostics[0].GetMessage().Should().Contain("contains itself");
    }

    [Fact]
    public void Cedar002_Fires_ForAnInlineRecordThatGrowsWithEveryGenericExpansion()
    {
        // Box<int> contains Box<Box<int>>, which contains Box<Box<Box<int>>>, and so on. Each type differs from the last,
        // so only the depth limit stops it.
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarEntity] public class Holder { [CedarAttribute] public Box<int> Item { get; set; } = new(); }
            public class Box<T> { [CedarAttribute] public Box<Box<T>>? Inner { get; set; } }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR002");
        run.HasFragment.Should().BeFalse();
    }

    [Fact]
    public void Cedar002_Fires_ForATypeThatIsASetOfTwoDifferentElementTypes()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarEntity] public class Holder { [CedarAttribute] public Multi M { get; set; } = new(); }
            public class Multi : IEnumerable<int>, IEnumerable<string>
            {
                public IEnumerator<int> GetEnumerator() => throw new NotImplementedException();
                IEnumerator<string> IEnumerable<string>.GetEnumerator() => throw new NotImplementedException();
                System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
            }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR002");
        run.Diagnostics[0].GetMessage().Should().Contain("more than one T");
    }

    [Fact]
    public void Cedar002_Fires_ForARecordThatContainsItself()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarRecord] public class Node { [CedarAttribute] public Node? Next { get; set; } }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR002");
        SpanText(run, run.Diagnostics[0]).Should().Be("Next");
        run.HasFragment.Should().BeFalse();
    }

    [Fact]
    public void Cedar002_Fires_ForRecordsThatContainEachOtherThroughASet()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarRecord] public class A { [CedarAttribute] public List<B> Items { get; set; } = new(); }
            [CedarRecord] public class B { [CedarAttribute] public A? Back { get; set; } }
            """));

        // Cedar rejects a cycle between common types, so the generator reports it once instead of emitting an invalid schema.
        run.DiagnosticIds.Should().Equal("CEDAR002");
        run.HasFragment.Should().BeFalse();
    }

    [Fact]
    public void Cedar002_DoesNotFire_ForEntitiesThatReferenceThemselvesOrEachOther()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarEntity] public class Folder { [CedarAttribute] public Folder? Parent { get; set; } [CedarAttribute] public File? Main { get; set; } }
            [CedarEntity] public class File { [CedarAttribute] public Folder? In { get; set; } }
            [CedarRecord] public class Tag { [CedarAttribute] public string Label { get; set; } = ""; }
            [CedarRecord] public class TagGroup { [CedarAttribute] public List<Tag> Tags { get; set; } = new(); }
            """));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void Cedar002_Fires_ForAClassOfAnotherAssembly()
    {
        var library = Library("public class Remote { }");

        var run = GeneratorHarness.Run(Sources.Bare("[CedarEntity] public class Thing { [CedarAttribute] public Remote R { get; set; } = new(); }"), new[] { library });

        run.DiagnosticIds.Should().Equal("CEDAR002");
    }

    [Theory]
    [InlineData("[CedarEntity] public class Remote { }")]
    [InlineData("[CedarRecord] public class Remote { }")]
    [InlineData("[CedarExternal(\"Identity::Tenant\")] public class Remote { }")]
    public void Cedar002_Fires_ForACedarTypeOfAnotherAssembly_BecauseItsAttributesAreNotRead(string declaration)
    {
        var library = Library(declaration);

        var run = GeneratorHarness.Run(Sources.Bare("[CedarEntity] public class Thing { [CedarAttribute] public Remote R { get; set; } = new(); }"), new[] { library });

        run.DiagnosticIds.Should().Equal("CEDAR002");
        run.Diagnostics[0].GetMessage().Should().Contain("another assembly");
    }

    // ---- CEDAR003 EnumRepresentationMissing -------------------------------------------------------------------

    [Theory]
    [InlineData("Plain")]
    [InlineData("Plain?")]
    [InlineData("List<Plain>")]
    [InlineData("Plain[]")]
    public void Cedar003_Fires_ForAnEnumWithoutCedarEnum_AlsoAsASetElement(string type)
    {
        var run = GeneratorHarness.Run(Sources.Subject("[CedarAttribute] public " + type + " P { get; set; } = default!;"));

        run.DiagnosticIds.Should().Equal("CEDAR003");
        run.Diagnostics[0].GetMessage().Should().Contain("'Plain'").And.Contain("'P'");
        SpanText(run, run.Diagnostics[0]).Should().Be("P");
        run.HasFragment.Should().BeFalse();
    }

    [Theory]
    [InlineData("Color")]
    [InlineData("Level")]
    [InlineData("Color?")]
    [InlineData("List<Level>")]
    public void Cedar003_DoesNotFire_ForAnEnumWithCedarEnum(string type)
    {
        var run = GeneratorHarness.Run(Sources.Subject("[CedarAttribute] public " + type + " P { get; set; } = default!;"));

        run.Diagnostics.Should().BeEmpty();
        run.HasFragment.Should().BeTrue();
        run.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void Cedar003_DoesNotFire_ForAnEnumOfAnotherAssemblyThatHasCedarEnum()
    {
        // CedarEnum is the one Cedar attribute that is read from referenced assemblies, and it needs no Cedar namespace there.
        var library = Library("[CedarEnum(CedarEnumRepresentation.Long)] public enum Remote { A = 1 }");

        var run = GeneratorHarness.Run(Sources.Bare("[CedarEntity] public class Thing { [CedarAttribute] public Remote R { get; set; } }"), new[] { library });

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        Sources.EntityAttribute(run.SchemaJson!, "T", "Thing", "R").Should().Be("{\"type\":\"Long\"}");
    }

    [Fact]
    public void Cedar003_Fires_ForAnEnumOfAnotherAssemblyWithoutCedarEnum()
    {
        var library = Library("public enum Remote { A }");

        var run = GeneratorHarness.Run(Sources.Bare("[CedarEntity] public class Thing { [CedarAttribute] public Remote R { get; set; } }"), new[] { library });

        run.DiagnosticIds.Should().Equal("CEDAR003");
    }

    // ---- CEDAR004 FromLinkMismatch ----------------------------------------------------------------------------

    private const string Model = """
        public class ModelBase { public long Total { get; set; } }
        public class Model : ModelBase
        {
            public string Number { get; set; } = "";
            public int Count { get; set; }
            public string? Note { get; set; }
            public List<string?> Tags { get; set; } = new();
        }
        """;

    private static GeneratorRun RunFrom(string members) => GeneratorHarness.Run(Sources.Bare(Model + "\n[CedarEntity(From = typeof(Model))] public class Schema {\n" + members + "\n}"));

    [Theory]
    [InlineData("[CedarAttribute] public string Missing { get; set; } = \"\";", "no property")]
    [InlineData("[CedarAttribute] public long Count { get; set; }", "'int'")]
    [InlineData("[CedarAttribute] public int? Count { get; set; }", "'int'")]
    [InlineData("[CedarAttribute] public string Total { get; set; } = \"\";", "'long'")]
    public void Cedar004_Fires_WhenAModelPropertyIsMissingOrHasAnotherType(string members, string reason)
    {
        var run = RunFrom(members);

        run.DiagnosticIds.Should().Equal("CEDAR004");
        run.Diagnostics[0].GetMessage().Should().Contain("'Model'").And.Contain(reason);
        run.HasFragment.Should().BeFalse();
    }

    [Fact]
    public void Cedar004_PointsAtTheProperty()
    {
        var run = RunFrom("[CedarAttribute] public string Missing { get; set; } = \"\";");

        SpanText(run, run.Diagnostics[0]).Should().Be("Missing");
    }

    [Theory]
    [InlineData("[CedarAttribute] public string Number { get; set; } = \"\";")]
    [InlineData("[CedarAttribute] public int Count { get; set; }")]
    [InlineData("[CedarAttribute] public long Total { get; set; }")]
    [InlineData("[CedarAttribute] public string Note { get; set; } = \"\";")]
    [InlineData("[CedarAttribute] public string? Number { get; set; }")]
    [InlineData("[CedarAttribute] public List<string> Tags { get; set; } = new();")]
    [InlineData("public string NotMarked { get; set; } = \"\";")]
    public void Cedar004_DoesNotFire_ForMatchingTypes_IgnoringReferenceTypeNullableAnnotations_AndWalkingBaseTypes(string members)
    {
        var run = RunFrom(members);

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void Cedar004_DoesNotFire_WithoutFrom()
    {
        var run = GeneratorHarness.Run(Sources.Bare(Model + "\n[CedarEntity] public class Schema { [CedarAttribute] public string Missing { get; set; } = \"\"; }"));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
    }

    // ---- CEDAR005 InvalidMemberOf -----------------------------------------------------------------------------

    private static GeneratorRun RunMemberOf(string memberOf, string declarations = "", IEnumerable<MetadataReference>? references = null) =>
        GeneratorHarness.Run(Sources.Bare(declarations + "\n[CedarEntity(MemberOf = " + memberOf + ")] public class Child { }"), references);

    [Theory]
    [InlineData("typeof(PlainClass)", "public class PlainClass { }")]
    [InlineData("typeof(Rec)", "[CedarRecord] public class Rec { }")]
    [InlineData("typeof(System.Uri)", "")]
    [InlineData("typeof(int)", "")]
    [InlineData("5", "")]
    [InlineData("new[] { typeof(Parent), typeof(Other) }", "[CedarEntity] public class Parent { } [CedarEntity] public class Other { }")]
    public void Cedar005_Fires_WhenMemberOfIsNotAnEntityOrStub(string memberOf, string declarations)
    {
        var run = RunMemberOf(memberOf, declarations);

        run.DiagnosticIds.Should().Equal("CEDAR005");
        run.Diagnostics[0].Severity.Should().Be(DiagnosticSeverity.Error);
        SpanText(run, run.Diagnostics[0]).Should().StartWith("CedarEntity(MemberOf = ");
        run.HasFragment.Should().BeFalse();
    }

    [Theory]
    [InlineData("\"Tenant\"")]
    [InlineData("\"A::\"")]
    [InlineData("\"::A\"")]
    [InlineData("\"1::B\"")]
    [InlineData("\"\"")]
    [InlineData("\"A:::B\"")]
    [InlineData("\"A::B C\"")]
    [InlineData("\"A::B-C\"")]
    [InlineData("\" A::B\"")]
    public void Cedar005_Fires_ForAMalformedString(string memberOf)
    {
        var run = RunMemberOf(memberOf);

        run.DiagnosticIds.Should().Equal("CEDAR005");
    }

    [Fact]
    public void Cedar005_Fires_ForAnEntityOfAnotherAssembly()
    {
        var library = Library("[CedarEntity] public class RemoteTenant { }");

        var run = RunMemberOf("typeof(RemoteTenant)", references: new[] { library });

        run.DiagnosticIds.Should().Equal("CEDAR005");
    }

    [Theory]
    [InlineData("\"Identity::Tenant\"")]
    [InlineData("\"A::B::C\"")]
    [InlineData("\"_a::_b1\"")]
    public void Cedar005_DoesNotFire_ForAValidFullyQualifiedString(string memberOf)
    {
        var run = RunMemberOf(memberOf);

        run.Diagnostics.Should().BeEmpty();
        run.HasFragment.Should().BeTrue();
        run.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void Cedar005_DoesNotFire_ForALocalEntity()
    {
        var run = RunMemberOf("typeof(Parent)", "[CedarEntity] public class Parent { }");

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void Cedar005_DoesNotFire_ForALocalStub()
    {
        var run = RunMemberOf("typeof(TenantRef)", "[CedarExternal(\"Identity::Tenant\")] public sealed class TenantRef { }");

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void Cedar005_DoesNotFire_WhenMemberOfIsNullOrNotSet()
    {
        var withNull = GeneratorHarness.Run(Sources.Bare("[CedarEntity(MemberOf = null)] public class A { }"));
        var notSet = GeneratorHarness.Run(Sources.Bare("[CedarEntity] public class B { }"));

        withNull.Diagnostics.Should().BeEmpty();
        withNull.CompilationErrors.Should().BeEmpty();
        notSet.Diagnostics.Should().BeEmpty();
        notSet.CompilationErrors.Should().BeEmpty();
    }

    // ---- CEDAR006 DuplicateName -------------------------------------------------------------------------------

    [Fact]
    public void Cedar006_Fires_ForTwoEntitiesWithTheSameNameInDifferentCSharpNamespaces_OnTheSecondDeclaration()
    {
        var source = Sources.Bare("""
            namespace One { [CedarEntity] public class Invoice { } }
            namespace Two { [CedarEntity] public class Invoice { } }
            """);

        var run = GeneratorHarness.Run(source);

        run.DiagnosticIds.Should().Equal("CEDAR006");
        run.Diagnostics[0].Severity.Should().Be(DiagnosticSeverity.Error);
        run.Diagnostics[0].GetMessage().Should().Contain("'T::Invoice'");
        SpanText(run, run.Diagnostics[0]).Should().Be("Invoice");
        run.Diagnostics[0].Location.SourceSpan.Start.Should().Be(source.LastIndexOf("Invoice", StringComparison.Ordinal));
        run.HasFragment.Should().BeFalse();
    }

    [Fact]
    public void Cedar006_ReportsEveryDeclarationAfterTheFirst()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            namespace One { [CedarEntity] public class Invoice { } }
            namespace Two { [CedarEntity] public class Invoice { } }
            namespace Three { [CedarEntity] public class Invoice { } }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR006", "CEDAR006");
    }

    [Fact]
    public void Cedar006_Fires_ForAnEntityAndARecordWithTheSameName()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            namespace One { [CedarEntity] public class Address { } }
            namespace Two { [CedarRecord] public class Address { } }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR006");
    }

    [Fact]
    public void Cedar006_Fires_ForTwoStubsThatNameTheSameType()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarExternal("Identity::Tenant")] public sealed class TenantA { }
            [CedarExternal("Identity::Tenant")] public sealed class TenantB { }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR006");
        run.Diagnostics[0].GetMessage().Should().Contain("'Identity::Tenant'");
    }

    [Fact]
    public void Cedar006_Fires_ForAStubThatNamesALocalEntity()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarEntity] public class Invoice { }
            [CedarExternal("T::Invoice")] public sealed class InvoiceRef { }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR006");
    }

    [Fact]
    public void Cedar006_Fires_ForTwoAttributesThatResolveToTheSameName()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarEntity]
            public class Thing
            {
                [CedarAttribute(Name = "Number")] public string First { get; set; } = "";
                [CedarAttribute] public string Number { get; set; } = "";
            }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR006");
        run.Diagnostics[0].GetMessage().Should().Contain("Attribute name 'Number'").And.Contain("'Thing'");
        SpanText(run, run.Diagnostics[0]).Should().Be("Number");
        run.HasFragment.Should().BeFalse();
    }

    [Fact]
    public void Cedar006_DoesNotFire_ForDistinctNames()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarEntity] public class Invoice { [CedarAttribute] public string Number { get; set; } = ""; }
            [CedarEntity] public class Order { [CedarAttribute] public string Number { get; set; } = ""; }
            [CedarRecord] public class Address { }
            [CedarExternal("Identity::Invoice")] public sealed class InvoiceRef { }
            """));

        // The same attribute name in two types, and a stub that shares only the simple name, are not duplicates.
        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void Cedar006_DoesNotFire_ForNamespacedDeclarationsWithDifferentSimpleNames()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            namespace One { [CedarEntity] public class Invoice { } }
            namespace Two { [CedarEntity] public class Receipt { } }
            """));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
    }

    // ---- CEDAR007 NoCedarProperties ---------------------------------------------------------------------------

    [Theory]
    [InlineData("public class Empty { }")]
    [InlineData("public struct Empty { }")]
    [InlineData("public class Empty { public string Plain { get; set; } = \"\"; }")]
    public void Cedar007_Fires_ForALocalTypeWithoutACedarAttributeProperty(string declaration)
    {
        var source = Sources.Bare(declaration + "\n[CedarEntity] public class Thing { [CedarAttribute] public Empty Value { get; set; } = new(); }");

        var run = GeneratorHarness.Run(source);

        run.DiagnosticIds.Should().Equal("CEDAR007");
        run.Diagnostics[0].Severity.Should().Be(DiagnosticSeverity.Error);
        run.HasFragment.Should().BeFalse();
    }

    [Fact]
    public void Cedar007_Fires_ForACollectionOfAnEmptyType()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public class Empty { }
            [CedarEntity] public class Thing { [CedarAttribute] public List<Empty> Values { get; set; } = new(); }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR007");
        run.Diagnostics[0].GetMessage().Should().Contain("'Values'");
        run.HasFragment.Should().BeFalse();
    }

    [Fact]
    public void Cedar007_Fires_ForAnEmptyTypeNestedInAnInlineRecord_OnTheNestedProperty()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public class Empty { }
            public class Outer { [CedarAttribute] public Empty Inner { get; set; } = new(); }
            [CedarEntity] public class Thing { [CedarAttribute] public Outer Value { get; set; } = new(); }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR007");
        run.Diagnostics[0].GetMessage().Should().Contain("'Inner'");
        SpanText(run, run.Diagnostics[0]).Should().Be("Inner");
        run.HasFragment.Should().BeFalse();
    }

    [Fact]
    public void Cedar007_DoesNotFire_WhenTheOnlyMarkedPropertyIsInherited()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public class Base { [CedarAttribute] public string Name { get; set; } = ""; }
            public class Derived : Base { }
            [CedarEntity] public class Thing { [CedarAttribute] public Derived Value { get; set; } = new(); }
            """));
        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        run.SchemaJson.Should().Contain("\"Value\"").And.Contain("\"Name\"");
    }
    [Fact]
    public void Cedar007_Fires_WhenNeitherTheTypeNorItsBaseClassesHaveAMarkedProperty()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public class Base { public string Name { get; set; } = ""; }
            public class Mid : Base { }
            public class Derived : Mid { }
            [CedarEntity] public class Thing { [CedarAttribute] public Derived Value { get; set; } = new(); }
            """));
        run.DiagnosticIds.Should().Equal("CEDAR007");
        run.Diagnostics[0].GetMessage().Should().Contain("'Derived'");
    }
    [Fact]
    public void Cedar007_IsReportedOncePerProperty_WhenSeveralEntitiesShareTheEmptyType()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public class Empty { }
            public class Holder { [CedarAttribute] public Empty Inner { get; set; } = new(); }
            [CedarEntity] public class A { [CedarAttribute] public Holder H { get; set; } = new(); }
            [CedarEntity] public class B { [CedarAttribute] public Holder H { get; set; } = new(); }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR007");
    }

    [Fact]
    public void Cedar007_MessageNamesBothFixes_AndTheSpanIsTheProperty()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public class Empty { }
            [CedarEntity] public class Thing { [CedarAttribute] public Empty Value { get; set; } = new(); }
            """));

        var message = run.Diagnostics.Single().GetMessage();
        message.Should().Contain("'Value'").And.Contain("'Empty'");
        message.Should().Contain("[CedarAttribute]");
        message.Should().Contain("Type = CedarType.String");
        SpanText(run, run.Diagnostics[0]).Should().Be("Value");
    }

    [Fact]
    public void Cedar007_DoesNotFire_ForAnEmptyCedarRecord()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarRecord] public class Empty { }
            [CedarEntity] public class Thing { [CedarAttribute] public Empty Value { get; set; } = new(); }
            """));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        Sources.EntityAttribute(run.SchemaJson!, "T", "Thing", "Value").Should().Be("{\"type\":\"T::Empty\"}");
    }

    [Fact]
    public void Cedar007_DoesNotFire_WhenTheTypeIsSetExplicitly()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public class Empty { }
            [CedarEntity] public class Thing { [CedarAttribute(Type = CedarType.String)] public Empty Value { get; set; } = new(); }
            """));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        Sources.EntityAttribute(run.SchemaJson!, "T", "Thing", "Value").Should().Be("{\"type\":\"String\"}");
    }

    [Fact]
    public void Cedar007_DoesNotFire_ForAnEmptyEntityOrStub()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarEntity] public class Tenant { }
            [CedarExternal("Identity::Group")] public sealed class GroupRef { }
            [CedarEntity] public class Thing
            {
                [CedarAttribute] public Tenant Owner { get; set; } = new();
                [CedarAttribute] public GroupRef Group { get; set; } = new();
            }
            """));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void Cedar007_DoesNotFire_ForATypeWithOneMarkedProperty()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public class Contact { [CedarAttribute] public string Email { get; set; } = ""; }
            [CedarEntity] public class Thing { [CedarAttribute] public Contact Value { get; set; } = new(); }
            """));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void Cedar007_DoesNotFire_ForAClassOfAnotherAssembly_WhichStaysCedar002()
    {
        var library = Library("public class Remote { }");

        var run = GeneratorHarness.Run(Sources.Bare("[CedarEntity] public class Thing { [CedarAttribute] public Remote R { get; set; } = new(); }"), new[] { library });

        run.DiagnosticIds.Should().Equal("CEDAR002");
    }

    [Fact]
    public void ADiagnosticOfANestedRecord_IsReportedOnceEvenWhenSeveralEntitiesUseIt()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarEntity] public class A { [CedarAttribute] public Shared S { get; set; } = new(); }
            [CedarEntity] public class B { [CedarAttribute] public Shared S { get; set; } = new(); }
            public class Shared { [CedarAttribute] public double Weight { get; set; } }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR002");
    }

    // ---- CEDAR008 InvalidAction -------------------------------------------------------------------------------

    private const string ActionTypes = """
        [CedarEntity] public class Invoice { }
        [CedarExternal("Identity::User")] public sealed class UserRef { }
        [CedarRecord] public class Ctx { }
        public class PlainClass { }
        """;

    private static string ActionSource(string body, string? cedarNamespace = "T") => Sources.Bare(ActionTypes + "\n" + body, cedarNamespace);

    [Theory]
    [InlineData("[CedarActions] public static class A { [CedarAction] public static readonly string X = \"x\"; }", "X")]
    [InlineData("[CedarActions] public static class A { [CedarAction] public string X = \"x\"; }", "X")]
    [InlineData("[CedarActions] public static class A { [CedarAction] public const int X = 1; }", "X")]
    [InlineData("[CedarActions] public static class A { [CedarAction] public const string X = \"\"; }", "X")]
    [InlineData("[CedarActions(Principal = typeof(PlainClass))] public static class A { [CedarAction] public const string X = \"x\"; }", "Principal = typeof(PlainClass)")]
    [InlineData("[CedarActions(Resource = typeof(PlainClass))] public static class A { [CedarAction] public const string X = \"x\"; }", "Resource = typeof(PlainClass)")]
    [InlineData("[CedarActions(Principal = typeof(Ctx))] public static class A { [CedarAction] public const string X = \"x\"; }", "Principal = typeof(Ctx)")]
    [InlineData("[CedarActions(Context = typeof(Invoice))] public static class A { [CedarAction] public const string X = \"x\"; }", "Context = typeof(Invoice)")]
    [InlineData("[CedarActions(Context = typeof(PlainClass))] public static class A { [CedarAction] public const string X = \"x\"; }", "Context = typeof(PlainClass)")]
    [InlineData("[CedarActions] public static class A { [CedarAction(Resource = typeof(PlainClass))] public const string X = \"x\"; }", "Resource = typeof(PlainClass)")]
    [InlineData("[CedarActions] public static class A { [CedarAction(Context = typeof(UserRef))] public const string X = \"x\"; }", "Context = typeof(UserRef)")]
    [InlineData("[CedarActions(Principal = typeof(PlainClass))] public enum A { [CedarAction] X }", "Principal = typeof(PlainClass)")]
    public void Cedar008_Fires_OnTheOffendingDeclarationOrArgument(string declaration, string expectedSpan)
    {
        var run = GeneratorHarness.Run(ActionSource(declaration));

        run.DiagnosticIds.Should().Equal("CEDAR008");
        run.Diagnostics[0].Severity.Should().Be(DiagnosticSeverity.Error);
        SpanText(run, run.Diagnostics[0]).Should().Be(expectedSpan);
        run.HasFragment.Should().BeFalse();
        run.ActionNamesSource.Should().BeNull();
    }

    [Fact]
    public void Cedar008_NamesTheActionAndTheReason()
    {
        var run = GeneratorHarness.Run(ActionSource("[CedarActions] public static class A { [CedarAction] public const string Empty = \"\"; }"));

        run.Diagnostics[0].GetMessage().Should().Be("Action 'Empty': the action name is empty");

        run = GeneratorHarness.Run(ActionSource("[CedarActions] public static class A { [CedarAction(Resource = typeof(PlainClass))] public const string X = \"read\"; }"));

        run.Diagnostics[0].GetMessage().Should().Contain("Action 'read'").And.Contain("'PlainClass'").And.Contain("resource");
    }

    [Fact]
    public void Cedar008_Fires_ForATypeOfAnotherAssembly()
    {
        var library = Library("[CedarEntity] public class Foreign { }\n[CedarRecord] public class ForeignContext { }");

        foreach (var argument in new[] { "Principal = typeof(Foreign)", "Resource = typeof(Foreign)", "Context = typeof(ForeignContext)" })
        {
            var run = GeneratorHarness.Run(
                Sources.Bare("[CedarActions(" + argument + ")] public static class A { [CedarAction] public const string X = \"x\"; }", "T"),
                new[] { library });

            run.DiagnosticIds.Should().BeEquivalentTo(new[] { "CEDAR008" }, argument);
            SpanText(run, run.Diagnostics[0]).Should().Be(argument);
        }
    }

    [Fact]
    public void Cedar008_ForAContainerDefault_IsReportedOnceNotPerAction()
    {
        var run = GeneratorHarness.Run(ActionSource("""
            [CedarActions(Principal = typeof(PlainClass))]
            public static class A
            {
                [CedarAction] public const string One = "one";
                [CedarAction] public const string Two = "two";
                [CedarAction] public const string Three = "three";
            }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR008");
    }

    [Fact]
    public void Cedar008_ReportsEveryBadActionOfAContainer()
    {
        var run = GeneratorHarness.Run(ActionSource("""
            [CedarActions]
            public static class A
            {
                [CedarAction] public const string Fine = "fine";
                [CedarAction] public const string Empty = "";
                [CedarAction] public static readonly string NotConst = "x";
            }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR008", "CEDAR008");
        run.Diagnostics.Select(d => SpanText(run, d)).Should().BeEquivalentTo("Empty", "NotConst");
    }

    [Theory]
    [InlineData("[CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice), Context = typeof(Ctx))] public static class A { [CedarAction] public const string X = \"x\"; }")]
    [InlineData("[CedarActions(Principal = typeof(Invoice), Resource = typeof(UserRef))] public static class A { [CedarAction] public const string X = \"x\"; }")]
    [InlineData("[CedarActions(Resource = typeof(Invoice))] public static class A { [CedarAction(Resource = typeof(UserRef))] public const string X = \"x\"; }")]
    [InlineData("[CedarActions] public static class A { [CedarAction(Principal = typeof(UserRef), Resource = typeof(Invoice), Context = typeof(Ctx))] public const string X = \"x\"; }")]
    [InlineData("[CedarActions(Principal = null, Resource = null, Context = null)] public static class A { [CedarAction] public const string X = \"x\"; }")]
    [InlineData("[CedarActions] public enum A { [CedarAction] X, [CedarAction(Principal = typeof(UserRef))] Y, Unmarked }")]
    [InlineData("[CedarActions] public struct A { [CedarAction] public const string X = \"x\"; }")]
    public void Cedar008_DoesNotFire_ForValidDeclarations(string declaration)
    {
        var run = GeneratorHarness.Run(ActionSource(declaration));

        run.Diagnostics.Should().BeEmpty();
        run.HasFragment.Should().BeTrue();
        run.ActionNamesSource.Should().NotBeNull();
        run.CompilationErrors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("[CedarActions(Principal = typeof(UserRef), Principals = new[] { typeof(UserRef) })] public static class A { [CedarAction] public const string X = \"x\"; }", "Principals = new[] { typeof(UserRef) }", "Principal and Principals cannot both be set. Use Principals for several types.")]
    [InlineData("[CedarActions(Resource = typeof(Invoice), Resources = new[] { typeof(Invoice) })] public static class A { [CedarAction] public const string X = \"x\"; }", "Resources = new[] { typeof(Invoice) }", "Resource and Resources cannot both be set. Use Resources for several types.")]
    [InlineData("[CedarActions] public static class A { [CedarAction(Principal = typeof(UserRef), Principals = new[] { typeof(UserRef) })] public const string X = \"x\"; }", "Principals = new[] { typeof(UserRef) }", "Principal and Principals cannot both be set. Use Principals for several types.")]
    [InlineData("[CedarActions] public static class A { [CedarAction(Resource = typeof(Invoice), Resources = new[] { typeof(Invoice) })] public const string X = \"x\"; }", "Resources = new[] { typeof(Invoice) }", "Resource and Resources cannot both be set. Use Resources for several types.")]
    [InlineData("[CedarActions] public enum A { [CedarAction(Resource = typeof(Invoice), Resources = new System.Type[0])] X }", "Resources = new System.Type[0]", "Resource and Resources cannot both be set. Use Resources for several types.")]
    public void Cedar008_Fires_WhenTheSingularAndThePluralOfOneSideAreBothSet(string declaration, string expectedSpan, string reason)
    {
        var run = GeneratorHarness.Run(ActionSource(declaration));
        run.DiagnosticIds.Should().Equal("CEDAR008");
        SpanText(run, run.Diagnostics[0]).Should().Be(expectedSpan);
        run.Diagnostics[0].GetMessage().Should().EndWith(reason);
        run.HasFragment.Should().BeFalse();
        run.ActionNamesSource.Should().BeNull();
    }
    [Theory]
    [InlineData("[CedarActions(Principals = new[] { typeof(UserRef), typeof(PlainClass) })] public static class A { [CedarAction] public const string X = \"x\"; }", "Principals = new[] { typeof(UserRef), typeof(PlainClass) }", "'PlainClass'")]
    [InlineData("[CedarActions(Resources = new[] { typeof(Invoice), typeof(string) })] public static class A { [CedarAction] public const string X = \"x\"; }", "Resources = new[] { typeof(Invoice), typeof(string) }", "'string'")]
    [InlineData("[CedarActions] public static class A { [CedarAction(Resources = new[] { typeof(Ctx) })] public const string X = \"x\"; }", "Resources = new[] { typeof(Ctx) }", "'Ctx'")]
    [InlineData("[CedarActions] public enum A { [CedarAction(Principals = new[] { typeof(Ctx) })] X }", "Principals = new[] { typeof(Ctx) }", "'Ctx'")]
    public void Cedar008_Fires_ForAnArrayElementThatIsNotAnEntityOrAStub(string declaration, string expectedSpan, string typeName)
    {
        var run = GeneratorHarness.Run(ActionSource(declaration));
        run.DiagnosticIds.Should().Equal("CEDAR008");
        SpanText(run, run.Diagnostics[0]).Should().Be(expectedSpan);
        run.Diagnostics[0].GetMessage().Should().Contain(typeName).And.Contain("is not a [CedarEntity] or [CedarExternal] type of this project");
        run.HasFragment.Should().BeFalse();
        run.ActionNamesSource.Should().BeNull();
    }
    [Fact]
    public void Cedar008_ForAnArrayElementOfAnotherAssembly_FiresOnTheArgument()
    {
        var library = Library("[CedarEntity] public class Foreign { }");
        var run = GeneratorHarness.Run(
            Sources.Bare("[CedarEntity] public class Local { }\n[CedarActions(Resources = new[] { typeof(Local), typeof(Foreign) })] public static class A { [CedarAction] public const string X = \"x\"; }", "T"),
            new[] { library });
        run.DiagnosticIds.Should().Equal("CEDAR008");
        SpanText(run, run.Diagnostics[0]).Should().Be("Resources = new[] { typeof(Local), typeof(Foreign) }");
    }
    [Fact]
    public void Cedar008_ForAContainerArray_IsReportedOnceNotPerAction()
    {
        var run = GeneratorHarness.Run(ActionSource("""
            [CedarActions(Resources = new[] { typeof(PlainClass) })]
            public static class A
            {
                [CedarAction] public const string One = "one";
                [CedarAction] public const string Two = "two";
            }
            """));
        run.DiagnosticIds.Should().Equal("CEDAR008");
    }
    [Theory]
    [InlineData("[CedarActions(Principals = new[] { typeof(UserRef), typeof(Invoice) }, Resources = new[] { typeof(Invoice), typeof(UserRef) })] public static class A { [CedarAction] public const string X = \"x\"; }")]
    [InlineData("[CedarActions(Principals = null, Resources = null)] public static class A { [CedarAction] public const string X = \"x\"; }")]
    [InlineData("[CedarActions(Principals = new System.Type[0], Resources = new System.Type[0])] public static class A { [CedarAction] public const string X = \"x\"; }")]
    [InlineData("[CedarActions] public static class A { [CedarAction(Principals = new[] { typeof(UserRef), typeof(UserRef) }, Resources = new System.Type[] { null, typeof(Invoice) })] public const string X = \"x\"; }")]
    [InlineData("[CedarActions(Principal = typeof(UserRef))] public static class A { [CedarAction(Principals = new[] { typeof(Invoice), typeof(UserRef) })] public const string X = \"x\"; }")]
    [InlineData("[CedarActions(Principals = new[] { typeof(UserRef) })] public static class A { [CedarAction(Principal = typeof(Invoice))] public const string X = \"x\"; }")]
    public void Cedar008_DoesNotFire_ForValidArrays(string declaration)
    {
        var run = GeneratorHarness.Run(ActionSource(declaration));
        run.Diagnostics.Should().BeEmpty();
        run.HasFragment.Should().BeTrue();
        run.CompilationErrors.Should().BeEmpty();
    }
    private static (string[] Principals, string[] Resources) AppliesTo(GeneratorRun run, string action)
    {
        using var document = System.Text.Json.JsonDocument.Parse(run.SchemaJson!);
        var applies = document.RootElement.GetProperty("T").GetProperty("actions").GetProperty(action).GetProperty("appliesTo");
        return (
            applies.GetProperty("principalTypes").EnumerateArray().Select(e => e.GetString()!).ToArray(),
            applies.GetProperty("resourceTypes").EnumerateArray().Select(e => e.GetString()!).ToArray());
    }
    [Fact]
    public void Actions_WithAnEmptyArray_KeepTheContainerDefault()
    {
        var run = GeneratorHarness.Run(ActionSource("""
            [CedarActions(Principals = new[] { typeof(UserRef) }, Resources = new[] { typeof(Invoice) })]
            public static class A
            {
                [CedarAction(Principals = new System.Type[0])] public const string EmptyArray = "emptyArray";
                [CedarAction(Resources = new System.Type[] { null })] public const string NullElement = "nullElement";
                [CedarAction(Principals = null)] public const string NullArray = "nullArray";
            }
            """));
        run.Diagnostics.Should().BeEmpty();
        foreach (var action in new[] { "emptyArray", "nullElement", "nullArray" })
        {
            var (principals, resources) = AppliesTo(run, action);
            principals.Should().Equal("Identity::User");
            resources.Should().Equal("T::Invoice");
        }
    }
    [Fact]
    public void Actions_WithSeveralTypes_ListThemSortedAndDistinct()
    {
        var run = GeneratorHarness.Run(ActionSource("""
            [CedarEntity] public class Alpha { }
            [CedarActions(Principals = new[] { typeof(UserRef), typeof(Invoice), typeof(UserRef) }, Resources = new[] { typeof(Invoice), typeof(Alpha) })]
            public static class A
            {
                [CedarAction] public const string Inherit = "inherit";
                [CedarAction(Resources = new[] { typeof(Invoice), typeof(Alpha), typeof(Invoice) })] public const string Plural = "plural";
                [CedarAction(Resource = typeof(Invoice))] public const string Singular = "singular";
            }
            """));
        run.Diagnostics.Should().BeEmpty();
        var inherit = AppliesTo(run, "inherit");
        inherit.Principals.Should().Equal("Identity::User", "T::Invoice");
        inherit.Resources.Should().Equal("T::Alpha", "T::Invoice");
        var plural = AppliesTo(run, "plural");
        plural.Principals.Should().Equal("Identity::User", "T::Invoice");
        plural.Resources.Should().Equal("T::Alpha", "T::Invoice");
        var singular = AppliesTo(run, "singular");
        singular.Principals.Should().Equal("Identity::User", "T::Invoice");
        singular.Resources.Should().Equal("T::Invoice");
    }
    [Fact]
    public void Actions_WithoutPrincipalAndResource_GetEmptyTypeLists_AndNoContext()
    {
        var run = GeneratorHarness.Run(ActionSource("[CedarActions] public static class A { [CedarAction] public const string X = \"x\"; }"));

        run.Diagnostics.Should().BeEmpty();
        using var document = System.Text.Json.JsonDocument.Parse(run.SchemaJson!);
        var applies = document.RootElement.GetProperty("T").GetProperty("actions").GetProperty("x").GetProperty("appliesTo");
        applies.GetProperty("principalTypes").GetArrayLength().Should().Be(0);
        applies.GetProperty("resourceTypes").GetArrayLength().Should().Be(0);
        applies.TryGetProperty("context", out _).Should().BeFalse();
    }

    [Fact]
    public void Actions_ResolveThePrincipalToAStubName_AndALocalEntityToTheQualifiedName()
    {
        var run = GeneratorHarness.Run(ActionSource("[CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice), Context = typeof(Ctx))] public static class A { [CedarAction] public const string X = \"x\"; }"));

        using var document = System.Text.Json.JsonDocument.Parse(run.SchemaJson!);
        var applies = document.RootElement.GetProperty("T").GetProperty("actions").GetProperty("x").GetProperty("appliesTo");
        applies.GetProperty("principalTypes")[0].GetString().Should().Be("Identity::User");
        applies.GetProperty("resourceTypes")[0].GetString().Should().Be("T::Invoice");
        applies.GetProperty("context").GetProperty("type").GetString().Should().Be("T::Ctx");
    }

    [Fact]
    public void AnActionContainer_IsAlsoReadWhenItIsNestedOrPartial()
    {
        var run = GeneratorHarness.Run(ActionSource("""
            public static class Outer
            {
                [CedarActions] public static partial class Inner { [CedarAction] public const string One = "one"; }
            }
            public static partial class Outer
            {
                public static partial class Inner { [CedarAction] public const string Two = "two"; }
            }
            """));

        run.Diagnostics.Should().BeEmpty();
        run.SchemaJson.Should().Contain("\"one\"").And.Contain("\"two\"");
        run.ActionNamesSource.Should().Contain("internal static class Inner").And.Contain("One").And.Contain("Two");
    }

    [Fact]
    public void ACedarActionOutsideACedarActionsType_IsIgnored()
    {
        var run = GeneratorHarness.Run(ActionSource("public static class A { [CedarAction] public const string X = \"x\"; }"));

        run.Diagnostics.Should().BeEmpty();
        run.ActionNamesSource.Should().BeNull();
        run.SchemaJson.Should().Contain("\"actions\": {}");
    }

    [Fact]
    public void AnActionName_WithQuotesAndNewlines_IsEscapedInTheSchemaAndInTheConstant()
    {
        var run = GeneratorHarness.Run(ActionSource("[CedarActions] public static class A { [CedarAction] public const string X = \"a\\\"b\\nc\"; }"));

        run.Diagnostics.Should().BeEmpty();
        using var document = System.Text.Json.JsonDocument.Parse(run.SchemaJson!);
        document.RootElement.GetProperty("T").GetProperty("actions").TryGetProperty("a\"b\nc", out _).Should().BeTrue();
        var names = run.OutputCompilation.GetTypeByMetadataName("Oproto.Cedar.Generated.CedarActionNames+A");
        names!.GetMembers("X").OfType<IFieldSymbol>().Single().ConstantValue.Should().Be("a\"b\nc");
    }

    [Fact]
    public void ActionMembers_ThatAreCSharpKeywords_AreEscapedInTheConstants()
    {
        var run = GeneratorHarness.Run(ActionSource("[CedarActions] public enum @event { [CedarAction] @class, [CedarAction] Plain }"));

        run.Diagnostics.Should().BeEmpty();
        run.ActionNamesSource.Should().Contain("internal static class @event").And.Contain("public const string @class = @\"class\";");
        run.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void AContainerWithoutActions_EmitsTheFragmentAndNoActionNames()
    {
        var run = GeneratorHarness.Run(ActionSource("[CedarActions] public static class A { }"));

        run.Diagnostics.Should().BeEmpty();
        run.HasFragment.Should().BeTrue();
        run.ActionNamesSource.Should().BeNull();
        run.SchemaJson.Should().Contain("\"actions\": {}");
    }

    [Fact]
    public void AnActionOnlyProject_EmitsASchemaWithEmptyEntityTypes()
    {
        var run = GeneratorHarness.Run(Sources.Bare("[CedarActions] public static class A { [CedarAction] public const string X = \"x\"; }", "Only"));

        run.Diagnostics.Should().BeEmpty();
        run.HasFragment.Should().BeTrue();
        run.ActionNamesSource.Should().NotBeNull();
        using var document = System.Text.Json.JsonDocument.Parse(run.SchemaJson!);
        document.RootElement.GetProperty("Only").GetProperty("entityTypes").EnumerateObject().Should().BeEmpty();
        document.RootElement.GetProperty("Only").TryGetProperty("commonTypes", out _).Should().BeFalse();
    }

    [Fact]
    public void AnActionOnlyProject_WithoutANamespace_IsCedar001_OnTheContainer()
    {
        var run = GeneratorHarness.Run(Sources.Bare("[CedarActions] public static class Container { [CedarAction] public const string X = \"x\"; }", cedarNamespace: null));

        run.DiagnosticIds.Should().Equal("CEDAR001");
        SpanText(run, run.Diagnostics[0]).Should().Be("Container");
        run.HasFragment.Should().BeFalse();
        run.ActionNamesSource.Should().BeNull();
    }

    [Fact]
    public void AnyOtherCedarError_SuppressesTheActionNamesToo()
    {
        var run = GeneratorHarness.Run(ActionSource("""
            [CedarActions] public static class A { [CedarAction] public const string X = "x"; }
            [CedarEntity] public class Broken { [CedarAttribute] public double Weight { get; set; } }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR002");
        run.HasFragment.Should().BeFalse();
        run.ActionNamesSource.Should().BeNull();
    }

    [Fact]
    public void Cedar006_Fires_ForTwoActionsWithOneName_AcrossContainers_OnTheSecondDeclaration()
    {
        var run = GeneratorHarness.Run(ActionSource("""
            [CedarActions] public static class First { [CedarAction] public const string Read = "read"; }
            [CedarActions] public static class Second { [CedarAction] public const string Open = "read"; }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR006");
        run.Diagnostics[0].GetMessage().Should().Be("Action name 'read' is declared more than once");
        SpanText(run, run.Diagnostics[0]).Should().Be("Open");
        run.HasFragment.Should().BeFalse();
        run.ActionNamesSource.Should().BeNull();
    }

    [Fact]
    public void Cedar006_Fires_ForTwoConstantsWithOneValue_InOneContainer()
    {
        var run = GeneratorHarness.Run(ActionSource("""
            [CedarActions] public static class A
            {
                [CedarAction] public const string One = "same";
                [CedarAction] public const string Two = "same";
                [CedarAction] public const string Three = "same";
            }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR006", "CEDAR006");
        run.Diagnostics.Select(d => SpanText(run, d)).Should().BeEquivalentTo("Two", "Three");
    }

    [Fact]
    public void Cedar006_Fires_ForAnEnumMemberAndAConstantWithOneName()
    {
        var run = GeneratorHarness.Run(ActionSource("""
            [CedarActions] public enum E { [CedarAction] View }
            [CedarActions] public static class C { [CedarAction] public const string Show = "View"; }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR006");
    }

    [Fact]
    public void Cedar006_Fires_ForTwoContainersWithOneSimpleName_OnTheSecond()
    {
        var run = GeneratorHarness.Run(ActionSource("""
            namespace One { [CedarActions] public static class Actions { [CedarAction] public const string A = "a"; } }
            namespace Two { [CedarActions] public static class Actions { [CedarAction] public const string B = "b"; } }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR006");
        run.Diagnostics[0].GetMessage().Should().Be("Action container name 'Actions' is declared more than once");
        run.Diagnostics[0].Location.GetLineSpan().StartLinePosition.Line.Should().BeGreaterThan(
            run.OutputCompilation.SyntaxTrees.Single().GetText().Lines.First(line => line.ToString().Contains("namespace One")).LineNumber);
    }

    [Fact]
    public void Cedar006_ForActions_UsesFilePathThenPositionToPickTheOriginal()
    {
        var compilation = GeneratorHarness.CreateCompilation(new[]
        {
            ("B.cs", "using Oproto.Cedar;\n[assembly: CedarNamespace(\"T\")]\n[CedarActions] public static class InB { [CedarAction] public const string X = \"dup\"; }"),
            ("A.cs", "using Oproto.Cedar;\n[CedarActions] public static class InA { [CedarAction] public const string Y = \"dup\"; }"),
        });
        var run = GeneratorHarness.Run(compilation);

        run.DiagnosticIds.Should().Equal("CEDAR006");
        run.Diagnostics[0].Location.GetLineSpan().Path.Should().Be("B.cs");
        SpanText(run, run.Diagnostics[0]).Should().Be("X");
    }

    [Fact]
    public void Cedar006_DoesNotFire_ForDistinctActionNamesAndContainers_AndActionNamesAreASeparateNameSpaceFromTypes()
    {
        var run = GeneratorHarness.Run(ActionSource("""
            [CedarActions] public static class First { [CedarAction] public const string Read = "Invoice"; }
            [CedarActions] public enum Second { [CedarAction] Open, [CedarAction] Close }
            """));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
    }

    // ---- policies: CEDAR009 to CEDAR012 and CEDAR006 for policy names -----------------------------------------------

    // Sets are List and HashSet so that Contains needs no using System.Linq, which Sources.Bare cannot add after the namespace attribute.
    private const string PolicyTypes = """
        [CedarExternal("Identity::User")]
        public sealed class UserRef
        {
            [CedarAttribute] public string Department { get; set; } = "";
            [CedarAttribute] public HashSet<string> Roles { get; set; } = new();
            public string Hidden { get; set; } = "";
        }
        [CedarExternal("Identity::Group")] public sealed class GroupRef { }
        [CedarExternal("Identity::Bare")] public sealed class BareRef { }
        public class BaseInvoice { [CedarAttribute] public string FromBase { get; set; } = ""; public string HiddenInBase { get; set; } = ""; }
        [CedarEnum(CedarEnumRepresentation.String)] public enum Color { Red, Green }
        [CedarEnum(CedarEnumRepresentation.Long)] public enum Level { Low = 1, High = 2 }
        public enum Plain { A, B }
        [CedarRecord] public class Address { [CedarAttribute] public string City { get; set; } = ""; }
        [CedarRecord] public class Ctx { [CedarAttribute] public string Reason { get; set; } = ""; public string Unmarked { get; set; } = ""; }
        [CedarRecord] public class OtherCtx { [CedarAttribute] public string Why { get; set; } = ""; }
        public class PlainClass { }
        [CedarEntity]
        public class Invoice : BaseInvoice
        {
            [CedarAttribute] public string Number { get; set; } = "";
            [CedarAttribute] public long Quantity { get; set; }
            [CedarAttribute] public decimal Total { get; set; }
            [CedarAttribute] public Color Color { get; set; }
            [CedarAttribute] public Level Level { get; set; }
            [CedarAttribute] public string? Notes { get; set; }
            [CedarAttribute] public bool Locked { get; set; }
            [CedarAttribute] public HashSet<string> Tags { get; set; } = new();
            [CedarAttribute] public Address Ship { get; set; } = new();
            [CedarAttribute] public UserRef Owner { get; set; } = new();
            [CedarAttribute] public BareRef Other { get; set; } = new();
            public string Unmarked { get; set; } = "";
        }
        [CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
        public static class Acts
        {
            [CedarAction] public const string Read = "read";
            [CedarAction(Context = typeof(Ctx))] public const string Approve = "approve";
            [CedarAction(Context = typeof(OtherCtx))] public const string Other = "other";
            public const string NotAnAction = "nope";
        }
        public static class NoContainer { [CedarAction] public const string Orphan = "orphan"; }
        """;

    private const string PolicyScope = "principal: p => p.Is<UserRef>(), action: a => a.Equals(Acts.Read), resource: r => r.Is<Invoice>()";

    // The Policies class has members that a policy refers to and that are no policies themselves.
    private static string PolicySource(string members, string? cedarNamespace = "T", string extraTypes = "") => Sources.Bare(
        PolicyTypes + "\n" + extraTypes + "\npublic static class Policies\n{\n"
        + "public static readonly string Dynamic = \"x\";\n"
        + "public const string Text = \"t\";\n"
        + "public static bool Check(UserRef p, Invoice r) => true;\n"
        + "public static Policy Shared => Policy.Permit(" + PolicyScope + ");\n"
        + "public static ScopeClause<UserRef> Scope(EntityScope scope) => scope.Is<UserRef>();\n"
        + members + "\n}\n",
        cedarNamespace);

    // One typed policy, named P, with the conditions that follow Policy.Permit(...).
    private static string TypedPolicy(string conditions) =>
        PolicySource("[CedarPolicy] public static Policy P => Policy.Permit(" + PolicyScope + ")" + conditions + ";");

    [Theory]
    [InlineData(".When((p, r) => { return true; })", "(p, r) => { return true; }")]
    [InlineData(".When((p, r) => r.Number.StartsWith(\"x\"))", "r.Number.StartsWith(\"x\")")]
    [InlineData(".When((p, r) => r.Number.Contains(\"x\"))", "r.Number.Contains(\"x\")")]
    [InlineData(".When((p, r) => r.Total > 100)", "r.Total")]
    [InlineData(".When((p, r) => r.Number == Policies.Dynamic)", "Policies")]
    [InlineData(".When((p, r) => r.Number == Plain.A.ToString())", "Plain.A.ToString()")]
    [InlineData(".When((p, r) => r.Number == (string)(object)Plain.B)", "(string)(object)Plain.B")]
    [InlineData(".When((p, r) => r.Number < \"x\")", "r.Number < \"x\"")]
    [InlineData(".When((p, r) => r.Number.CompareTo(\"x\") < 0)", "r.Number.CompareTo(\"x\")")]
    [InlineData(".When((p, r) => r.Notes == null)", "null")]
    [InlineData(".When((p, r) => r.Quantity + 1 > 3)", "r.Quantity + 1")]
    [InlineData(".When((p, r) => r.Locked ? true : false)", "r.Locked ? true : false")]
    [InlineData(".When(Policies.Check)", "Policies.Check")]
    [InlineData(".When((p, r) => r.Tags == r.Tags)", "r.Tags == r.Tags")]
    [InlineData(".When((p, r) => r.Tags.Contains(\"x\", StringComparer.Ordinal))", "r.Tags.Contains(\"x\", StringComparer.Ordinal)")]
    [InlineData(".When((p, r) => Policy.Has(p))", "p")]
    [InlineData(".When((p, r) => r.Number.Length > 1)", "r.Number.Length")]
    [InlineData(".When((p, r) => r.Locked is true)", "r.Locked is true")]
    [InlineData(".When((p, r) => r.Number == \"a\" || r.Quantity)", "r.Quantity")]
    public void Cedar009_Fires_ForAnExpressionThatTheTypedFormDoesNotSupport(string conditions, string expectedSpan)
    {
        var run = GeneratorHarness.Run(TypedPolicy(conditions));

        run.DiagnosticIds.Should().Equal("CEDAR009");
        run.Diagnostics[0].Severity.Should().Be(DiagnosticSeverity.Error);
        SpanText(run, run.Diagnostics[0]).Should().Be(expectedSpan);
        run.Diagnostics[0].GetMessage().Should().StartWith("Policy 'P': ").And.EndWith("Use raw Cedar text ([CedarPolicy] on a const string) for this policy.");
        run.HasFragment.Should().BeFalse();
        run.PoliciesJson.Should().BeNull();
    }

    [Theory]
    [InlineData("[CedarPolicy] public Policy P => Policy.Permit(" + PolicyScope + ");", "P")]
    [InlineData("[CedarPolicy] public static Policy P(int x) => Policy.Permit(" + PolicyScope + ");", "P")]
    [InlineData("[CedarPolicy] public static Policy P<T>() => Policy.Permit(" + PolicyScope + ");", "P")]
    [InlineData("[CedarPolicy] public static Policy P() { return Policy.Permit(" + PolicyScope + "); }", "P")]
    [InlineData("[CedarPolicy] public static Policy P() { var scope = \"x\"; return Policy.Permit(" + PolicyScope + "); }", "P")]
    [InlineData("[CedarPolicy] public static Policy P { get { return Policy.Permit(" + PolicyScope + "); } }", "P")]
    [InlineData("[CedarPolicy] public static Policy P { get; }", "P")]
    [InlineData("[CedarPolicy] public static string P => \"permit (principal, action, resource);\";", "P")]
    [InlineData("[CedarPolicy] public static string P() => \"permit (principal, action, resource);\";", "P")]
    [InlineData("[CedarPolicy] public static readonly string P = \"permit (principal, action, resource);\";", "P")]
    [InlineData("[CedarPolicy] public string P = \"permit (principal, action, resource);\";", "P")]
    [InlineData("[CedarPolicy] public const int P = 1;", "P")]
    [InlineData("[CedarPolicy] public const string P = \"\";", "P")]
    [InlineData("[CedarPolicy] public const string P = \" \\r\\n\\t \";", "P")]
    [InlineData("[CedarPolicy] public const string P = null;", "P")]
    [InlineData("[CedarPolicy] public static Policy P => Policies.Shared;", "Policies.Shared")]
    [InlineData("[CedarPolicy] public static Policy P => Policy.Permit(" + PolicyScope + ").When((p, r) => true).ToString();", "Policy.Permit(" + PolicyScope + ").When((p, r) => true).ToString()")]
    [InlineData("[CedarPolicy(Name = \"\")] public const string P = \"permit (principal, action, resource);\";", "Name = \"\"")]
    public void Cedar009_Fires_ForAMemberThatIsNotAPolicy(string member, string expectedSpan)
    {
        var run = GeneratorHarness.Run(PolicySource(member));

        run.DiagnosticIds.Should().Equal("CEDAR009");
        SpanText(run, run.Diagnostics[0]).Should().Be(expectedSpan);
        run.HasFragment.Should().BeFalse();
        run.PoliciesJson.Should().BeNull();
    }

    [Fact]
    public void Cedar009_NamesThePolicyAndTheReason_AndPointsToRawText()
    {
        var run = GeneratorHarness.Run(PolicySource("[CedarPolicy] public static readonly string P = \"permit (principal, action, resource);\";"));

        run.Diagnostics[0].GetMessage().Should().Be(
            "Policy 'P': 'P' is not a const string field. A policy is a const string field, or a static property or method that returns Policy. Use raw Cedar text ([CedarPolicy] on a const string) for this policy.");

        run = GeneratorHarness.Run(TypedPolicy(".When((p, r) => r.Number.StartsWith(\"x\"))"));

        run.Diagnostics[0].GetMessage().Should().StartWith("Policy 'P': the call 'r.Number.StartsWith(\"x\")' is not supported. A condition can call only Contains, Policy.Has and Policy.Entity. ");

        run = GeneratorHarness.Run(PolicySource("[CedarPolicy(Name = \"\")] public const string P = \"permit (principal, action, resource);\";"));

        run.Diagnostics[0].GetMessage().Should().Be("Policy 'P': the policy name is empty");

        run = GeneratorHarness.Run(PolicySource("[CedarPolicy(Name = \"pinned\")] public const string P = \"\";"));

        run.Diagnostics[0].GetMessage().Should().StartWith("Policy 'pinned': the policy text is empty");
    }

    [Fact]
    public void Cedar009_ReportsOnlyTheFirstProblemOfAPolicy_AndEveryPolicyWithAProblem()
    {
        var run = GeneratorHarness.Run(PolicySource("""
            [CedarPolicy] public static Policy First => Policy.Permit(principal: p => p.Is<UserRef>(), action: a => a.Equals(Acts.Read), resource: r => r.Is<Invoice>())
                .When((p, r) => r.Number.StartsWith("x") && r.Total > 1)
                .Unless((p, r) => r.Number.EndsWith("y"));
            [CedarPolicy] public static Policy Second => Policy.Permit(principal: p => p.Is<UserRef>(), action: a => a.Equals(Acts.Read), resource: r => r.Is<Invoice>())
                .When((p, r) => r.Quantity > r.Total);
            """));

        run.DiagnosticIds.Should().Equal("CEDAR009", "CEDAR009");
        run.Diagnostics.Select(d => SpanText(run, d)).Should().Equal("r.Number.StartsWith(\"x\")", "r.Total");
    }

    [Fact]
    public void Cedar009_ForAMethodGroupAsTheScope_PointsAtTheArgument()
    {
        var run = GeneratorHarness.Run(PolicySource(
            "[CedarPolicy] public static Policy P => Policy.Permit(principal: Policies.Scope, action: a => a.Any(), resource: r => r.Any());"));

        run.DiagnosticIds.Should().Equal("CEDAR009");
        SpanText(run, run.Diagnostics[0]).Should().Be("Policies.Scope");
    }

    [Theory]
    [InlineData("principal: p => Policies.Scope(p), action: a => a.Any(), resource: r => r.Any()", "Policies.Scope(p)")]
    [InlineData("principal: p => { return p.Any(); }, action: a => a.Any(), resource: r => r.Any()", "p => { return p.Any(); }")]
    [InlineData("principal: p => p.Equals(null) ? p.Any() : p.Any(), action: a => a.Any(), resource: r => r.Any()", "p.Equals(null) ? p.Any() : p.Any()")]
    [InlineData("principal: p => p.Any(), action: a => a.GetHashCode() == 0 ? a.Any() : a.Any(), resource: r => r.Any()", "a.GetHashCode() == 0 ? a.Any() : a.Any()")]
    public void Cedar009_ForAScopeThatIsNotOneCallOnTheParameter_PointsAtTheBody(string scope, string expectedSpan)
    {
        var run = GeneratorHarness.Run(PolicySource("[CedarPolicy] public static Policy P => Policy.Permit(" + scope + ");"));

        run.DiagnosticIds.Should().Equal("CEDAR009");
        SpanText(run, run.Diagnostics[0]).Should().Be(expectedSpan);
    }

    [Theory]
    [InlineData(".When((p, r) => r.Locked)")]
    [InlineData(".When((p, r) => (r.Locked))")]
    [InlineData(".When(static (p, r) => r.Locked)")]
    [InlineData(".When((UserRef p, Invoice r) => r.Locked)")]
    [InlineData(".When(condition: (p, r) => r.Locked)")]
    [InlineData(".When((_, r) => r.Locked)")]
    [InlineData(".When((p, r) => true)")]
    [InlineData(".When((p, r) => r.Locked).Unless((p, r) => !r.Locked)")]
    [InlineData(".When((p, r) => r.Quantity == 1 + 2)")]
    [InlineData(".When((p, r) => r.Number == Policies.Text)")]
    [InlineData(".When((p, r) => r.Number == \"a\" + \"b\")")]
    [InlineData(".When((p, r) => r.Color == Color.Red && r.Level == Level.High)")]
    [InlineData(".When((p, r) => r.Tags.Contains(p.Department))")]
    [InlineData(".When((p, r) => p.Roles.Contains(\"a\") && r.Ship.City == \"Oslo\")")]
    [InlineData(".When((p, r) => r.Owner == p && r.Owner.Department == p.Department)")]
    [InlineData(".When((p, r) => Policy.Has(r.Ship.City) || Policy.Has(r.Notes))")]
    public void Cedar009_DoesNotFire_ForExpressionsThatTheTypedFormSupports(string conditions)
    {
        var run = GeneratorHarness.Run(TypedPolicy(conditions));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        run.PoliciesJson.Should().NotBeNull();
    }

    [Fact]
    public void Cedar009_ForAnEnumConstantWithoutCedarEnum_NamesTheEnum()
    {
        // An enum without [CedarEnum] cannot be an attribute (CEDAR003), but a constant of it can appear in a condition.
        var run = GeneratorHarness.Run(TypedPolicy(".When((p, r) => Plain.A == Plain.B)"));

        run.DiagnosticIds.Should().Equal("CEDAR009");
        SpanText(run, run.Diagnostics[0]).Should().Be("Plain.A");
        run.Diagnostics[0].GetMessage().Should().StartWith("Policy 'P': the enum 'Plain' has no [CedarEnum] attribute. ");
    }

    // ---- CEDAR010 PolicyAttributeUnavailable ------------------------------------------------------------------

    [Theory]
    [InlineData(".When((p, r) => r.Unmarked == \"x\")", "r.Unmarked", "'Unmarked'", "'Invoice'", "not marked [CedarAttribute]")]
    [InlineData(".When((p, r) => p.Hidden == \"x\")", "p.Hidden", "'Hidden'", "'UserRef'", "the stub 'Identity::User' does not declare it")]
    [InlineData(".When((p, r) => r.HiddenInBase == \"x\")", "r.HiddenInBase", "'HiddenInBase'", "'Invoice'", "not marked [CedarAttribute]")]
    [InlineData(".When((p, r) => r.Other.Anything == \"x\")", "r.Other.Anything", "'Anything'", "'BareRef'", "no property with this name")]
    [InlineData(".When((p, r) => r.Missing == \"x\")", "r.Missing", "'Missing'", "'Invoice'", "no property with this name")]
    [InlineData(".When((p, r) => r.Ship.Zip == \"x\")", "r.Ship.Zip", "'Zip'", "'Address'", "no property with this name")]
    [InlineData(".When((p, r) => Policy.Has(r.Unmarked))", "r.Unmarked", "'Unmarked'", "'Invoice'", "not marked [CedarAttribute]")]
    [InlineData(".When((p, r) => r.Tags.Contains(r.Unmarked))", "r.Unmarked", "'Unmarked'", "'Invoice'", "not marked [CedarAttribute]")]
    public void Cedar010_Fires_ForAnAttributeThatTheTypeDoesNotExport(string conditions, string expectedSpan, string attribute, string type, string reason)
    {
        var run = GeneratorHarness.Run(TypedPolicy(conditions));

        run.DiagnosticIds.Should().Equal("CEDAR010");
        run.Diagnostics[0].Severity.Should().Be(DiagnosticSeverity.Error);
        SpanText(run, run.Diagnostics[0]).Should().Be(expectedSpan);
        run.Diagnostics[0].GetMessage().Should().StartWith("Policy 'P': attribute " + attribute + " is not available on " + type + ": ").And.Contain(reason);
        run.HasFragment.Should().BeFalse();
        run.PoliciesJson.Should().BeNull();
    }

    [Fact]
    public void Cedar010_AndCedar013_Fire_ForAPropertyOfAGenericBaseClassOfAnotherAssembly()
    {
        var library = Library("public class LibBase<T> { [CedarAttribute] public string FromLib { get; set; } = \"\"; }");
        var run = GeneratorHarness.Run(
            PolicySource(
                "[CedarPolicy] public static Policy P => Policy.Permit(principal: p => p.Any(), action: a => a.Any(), resource: r => r.Is<LibInvoice>()).When((p, r) => r.FromLib == \"x\");",
                extraTypes: "[CedarEntity] public class LibInvoice : LibBase<int> { }"),
            new[] { library });
        run.DiagnosticIds.Should().BeEquivalentTo("CEDAR010", "CEDAR013");
        var unavailable = run.Diagnostics.Single(d => d.Id == "CEDAR010");
        SpanText(run, unavailable).Should().Be("r.FromLib");
        unavailable.GetMessage().Should().Contain("declared on 'LibBase<int>' in another assembly").And.Contain("CEDAR013");
    }
    [Fact]
    public void Cedar010_Fires_ForAnAttributeOfAPrincipalTypeOfAnotherAssembly()
    {
        // Is<Foreign>() is CEDAR011, so the type is named by hand here. The code does not compile, and the policy reports the attribute anyway.
        var library = Library("[CedarEntity] public class Foreign { [CedarAttribute] public string X { get; set; } = \"\"; }");

        var run = GeneratorHarness.Run(
            PolicySource("[CedarPolicy] public static Policy P => Policy.Permit<Foreign, Invoice>(principal: p => p.Any(), action: a => a.Any(), resource: r => r.Any()).When((p, r) => p.X == \"x\");"),
            new[] { library });

        run.DiagnosticIds.Should().Equal("CEDAR010");
        SpanText(run, run.Diagnostics[0]).Should().Be("p.X");
        run.Diagnostics[0].GetMessage().Should().Contain("on 'Foreign'").And.Contain("declared in another assembly");
    }

    [Fact]
    public void Cedar010_ForAnAttributeWithoutACedarType_ComesAfterTheCedar002OfItsDeclaration()
    {
        var run = GeneratorHarness.Run(PolicySource(
            "[CedarPolicy] public static Policy P => Policy.Permit(principal: p => p.Any(), action: a => a.Any(), resource: r => r.Is<Broken>()).When((p, r) => Policy.Has(r.Weight));",
            extraTypes: "[CedarEntity] public class Broken { [CedarAttribute] public double Weight { get; set; } }"));

        run.DiagnosticIds.Should().BeEquivalentTo(new[] { "CEDAR002", "CEDAR010" });
        run.Diagnostics.Single(d => d.Id == "CEDAR010").GetMessage().Should().Contain("has no Cedar type");
    }

    [Theory]
    [InlineData("a => a.Any()", "(p, r, c) => c.Reason == \"x\"", "Ctx", "the context can be read only when the action scope is Equals(<an action that declares a Context>)")]
    [InlineData("a => a.Equals(Acts.Read)", "(p, r, c) => c.Reason == \"x\"", "Ctx", "the action 'read' declares no Context")]
    [InlineData("a => a.Equals(Acts.Other)", "(p, r, c) => c.Reason == \"x\"", "Ctx", "the action 'other' declares the context 'OtherCtx', and When<TContext> must name that type")]
    [InlineData("a => a.Equals(Acts.Approve)", "(p, r, c) => c.Unmarked == \"x\"", "Ctx", "not marked [CedarAttribute]")]
    [InlineData("a => a.Equals(Acts.Approve)", "(p, r, c) => c.Missing == \"x\"", "Ctx", "no property with this name")]
    public void Cedar010_Fires_ForTheContextOfAnActionThatTheScopeDoesNotProvide(string action, string condition, string type, string reason)
    {
        var run = GeneratorHarness.Run(PolicySource(
            "[CedarPolicy] public static Policy P => Policy.Permit(principal: p => p.Is<UserRef>(), action: " + action + ", resource: r => r.Is<Invoice>())"
            + ".When<Ctx>(" + condition + ");"));

        run.DiagnosticIds.Should().Equal("CEDAR010");
        run.Diagnostics[0].GetMessage().Should().Contain("on '" + type + "'").And.Contain(reason);
        SpanText(run, run.Diagnostics[0]).Should().StartWith("c.");
    }

    private const string ActionSetTypes = "[CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice), Context = typeof(Ctx))] public static class Sets { [CedarAction] public const string One = \"one\"; [CedarAction] public const string Two = \"two\"; }";
    private static string ActionSetPolicy(string action, string? conditions = null) => PolicySource(
        "[CedarPolicy] public static Policy P => Policy.Permit(principal: p => p.Is<UserRef>(), action: " + action + ", resource: r => r.Is<Invoice>())" + conditions + ";",
        extraTypes: ActionSetTypes);
    [Theory]
    [InlineData("a => a.In(Acts.Read, Sets.One)", "'read', 'one'")]
    [InlineData("a => a.In(Sets.One, Acts.Other)", "'one', 'other'")]
    [InlineData("a => a.In(Sets.One, Acts.Read, Sets.Two)", "'one', 'read', 'two'")]
    public void Cedar010_Fires_ForAnActionSetWhoseActionsDoNotShareTheContext(string action, string names)
    {
        var run = GeneratorHarness.Run(ActionSetPolicy(action, ".When<Ctx>((p, r, c) => c.Reason == \"x\")"));
        run.DiagnosticIds.Should().Equal("CEDAR010");
        var message = run.Diagnostics[0].GetMessage();
        message.Should().Contain("the actions " + names + " do not all declare the context 'Ctx'").And.Contain("write the policy as raw text");
        SpanText(run, run.Diagnostics[0]).Should().Be("c.Reason");
    }
    [Fact]
    public void Cedar010_DoesNotFire_ForAnActionSet_WhenTheContextIsSharedOrNotRead()
    {
        var shared = GeneratorHarness.Run(ActionSetPolicy("a => a.In(Sets.One, Sets.Two)", ".When<Ctx>((p, r, c) => c.Reason == \"x\")"));
        shared.Diagnostics.Should().BeEmpty();
        shared.PoliciesJson.Should().Contain("action in [T::Action::\\\"one\\\", T::Action::\\\"two\\\"]").And.Contain("context.Reason == \\\"x\\\"");
        // The context is read only when the condition touches it: mixed contexts are fine for a condition that does not.
        var unused = GeneratorHarness.Run(ActionSetPolicy("a => a.In(Acts.Read, Sets.One)", ".When((p, r) => r.Locked)"));
        unused.Diagnostics.Should().BeEmpty();
        var threeParameters = GeneratorHarness.Run(ActionSetPolicy("a => a.In(Acts.Read, Acts.Other)", ".When<Ctx>((p, r, c) => r.Locked)"));
        threeParameters.Diagnostics.Should().BeEmpty();
    }
    [Fact]
    public void Cedar010_KeepsTheSingleActionMessages_ForAListOfOneAction()
    {
        var run = GeneratorHarness.Run(ActionSetPolicy("a => a.In(Acts.Read)", ".When<Ctx>((p, r, c) => c.Reason == \"x\")"));
        run.DiagnosticIds.Should().Equal("CEDAR010");
        run.Diagnostics[0].GetMessage().Should().Contain("the action 'read' declares no Context");
    }
    [Theory]
    [InlineData("a => a.In()", "an action list needs at least one action")]
    [InlineData("a => a.In(new object[0])", null)]
    public void ActionSet_IsRejected_WhenItHasNoAction(string action, string? reason)
    {
        var run = GeneratorHarness.Run(ActionSetPolicy(action));
        if (reason is null)
        {
            // An array is an argument that is not an action.
            run.DiagnosticIds.Should().Equal("CEDAR012");
            return;
        }
        run.DiagnosticIds.Should().Equal("CEDAR009");
        run.Diagnostics[0].GetMessage().Should().Contain(reason).And.Contain("raw");
        run.HasFragment.Should().BeFalse();
    }
    [Theory]
    [InlineData("\"read\"")]
    [InlineData("Acts.NotAnAction")]
    [InlineData("NoContainer.Orphan")]
    public void Cedar012_Fires_ForAnActionSetElementThatIsNotDeclared(string element)
    {
        var run = GeneratorHarness.Run(ActionSetPolicy("a => a.In(Acts.Read, " + element + ")"));
        run.DiagnosticIds.Should().Equal("CEDAR012");
        SpanText(run, run.Diagnostics[0]).Should().Be(element);
        run.HasFragment.Should().BeFalse();
    }
    [Fact]
    public void Cedar010_DoesNotFire_ForTheContextOfTheNamedAction_AndNotForAnUnusedContextParameter()
    {
        var provided = GeneratorHarness.Run(PolicySource(
            "[CedarPolicy] public static Policy P => Policy.Permit(principal: p => p.Is<UserRef>(), action: a => a.Equals(Acts.Approve), resource: r => r.Is<Invoice>())"
            + ".When<Ctx>((p, r, c) => c.Reason == \"x\" && Policy.Has(c.Reason));"));

        provided.Diagnostics.Should().BeEmpty();
        provided.PoliciesJson.Should().Contain("context.Reason == \\\"x\\\" && context has Reason");

        // A three-parameter condition that never touches the context is fine, whatever the action scope is.
        var unused = GeneratorHarness.Run(PolicySource(
            "[CedarPolicy] public static Policy P => Policy.Permit(principal: p => p.Is<UserRef>(), action: a => a.Any(), resource: r => r.Is<Invoice>())"
            + ".When<Ctx>((p, r, c) => r.Locked);"));

        unused.Diagnostics.Should().BeEmpty();
    }

    // ---- CEDAR011 PolicyTypeInvalid ---------------------------------------------------------------------------

    [Theory]
    [InlineData("principal: p => p.Is<PlainClass>(), action: a => a.Any(), resource: r => r.Any()", "PlainClass")]
    [InlineData("principal: p => p.Any(), action: a => a.Any(), resource: r => r.Is<Ctx>()", "Ctx")]
    [InlineData("principal: p => p.Any(), action: a => a.Any(), resource: r => r.Is<Plain>()", "Plain")]
    [InlineData("principal: p => p.In(Policy.Entity<PlainClass>(\"x\")), action: a => a.Any(), resource: r => r.Any()", "PlainClass")]
    [InlineData("principal: p => p.IsIn<UserRef, PlainClass>(Policy.Entity<PlainClass>(\"x\")), action: a => a.Any(), resource: r => r.Any()", "PlainClass")]
    [InlineData("principal: p => p.IsIn<PlainClass, GroupRef>(Policy.Entity<GroupRef>(\"x\")), action: a => a.Any(), resource: r => r.Any()", "PlainClass")]
    [InlineData("principal: p => p.Equals(Policy.Entity<Ctx>(\"x\")), action: a => a.Any(), resource: r => r.Any()", "Ctx")]
    [InlineData("principal: p => p.Any(), action: a => a.Any(), resource: r => r.Equals(Policy.Entity<PlainClass>(\"x\"))", "PlainClass")]
    [InlineData("principal: p => p.Is<Foreign>(), action: a => a.Any(), resource: r => r.Any()", "Foreign")]
    [InlineData("principal: p => p.Any(), action: a => a.Any(), resource: r => r.In(Policy.Entity<Foreign>(\"x\"))", "Foreign")]
    public void Cedar011_Fires_ForATypeThatIsNotAnEntityOrAStub(string scope, string expectedSpan)
    {
        var library = Library("[CedarEntity] public class Foreign { }");

        var run = GeneratorHarness.Run(PolicySource("[CedarPolicy] public static Policy P => Policy.Permit(" + scope + ");"), new[] { library });

        run.DiagnosticIds.Should().Equal("CEDAR011");
        run.Diagnostics[0].Severity.Should().Be(DiagnosticSeverity.Error);
        SpanText(run, run.Diagnostics[0]).Should().Be(expectedSpan);
        run.Diagnostics[0].GetMessage().Should().Be("Policy 'P': '" + expectedSpan + "' is not a [CedarEntity] or [CedarExternal] type of this project");
        run.HasFragment.Should().BeFalse();
        run.PoliciesJson.Should().BeNull();
    }

    [Fact]
    public void Cedar011_Fires_ForAnEntityOperandOfAnUnsupportedType()
    {
        var run = GeneratorHarness.Run(PolicySource(
            "[CedarPolicy] public static Policy P => Policy.Permit(principal: p => p.Any(), action: a => a.Any(), resource: r => r.Any()).When((p, r) => p == Policy.Entity<PlainClass>(\"x\"));"));

        run.DiagnosticIds.Should().Equal("CEDAR011");
        SpanText(run, run.Diagnostics[0]).Should().Be("PlainClass");
    }

    [Fact]
    public void Cedar011_DoesNotFire_ForAnEntityAStubAndTheirUids()
    {
        var run = GeneratorHarness.Run(PolicySource(
            "[CedarPolicy] public static Policy P => Policy.Permit(principal: p => p.IsIn<UserRef, GroupRef>(Policy.Entity<GroupRef>(\"g\")), action: a => a.Any(), resource: r => r.Equals(Policy.Entity<Invoice>(\"i\")));"));

        run.Diagnostics.Should().BeEmpty();
        run.PoliciesJson.Should().Contain("principal is Identity::User in Identity::Group::\\\"g\\\"").And.Contain("resource == T::Invoice::\\\"i\\\"");
    }

    // ---- CEDAR012 ActionNotDeclared ---------------------------------------------------------------------------

    [Theory]
    [InlineData("\"read\"")]
    [InlineData("Acts.NotAnAction")]
    [InlineData("NoContainer.Orphan")]
    [InlineData("Policies.Text")]
    [InlineData("Policies.Dynamic")]
    [InlineData("LibActs.Remote")]
    [InlineData("(string)Acts.Read + \"x\"")]
    [InlineData("string.Empty")]
    public void Cedar012_Fires_ForAnActionThatIsNotDeclared(string argument)
    {
        var library = Library("[CedarActions] public static class LibActs { [CedarAction] public const string Remote = \"remote\"; }");

        var run = GeneratorHarness.Run(
            PolicySource("[CedarPolicy] public static Policy P => Policy.Permit(principal: p => p.Any(), action: a => a.Equals(" + argument + "), resource: r => r.Any());"),
            new[] { library });

        run.DiagnosticIds.Should().Equal("CEDAR012");
        run.Diagnostics[0].Severity.Should().Be(DiagnosticSeverity.Error);
        SpanText(run, run.Diagnostics[0]).Should().Be(argument);
        run.Diagnostics[0].GetMessage().Should().Be(
            "Policy 'P': '" + argument + "' is not an action. Reference a field marked [CedarAction] in a type marked [CedarActions].");
        run.HasFragment.Should().BeFalse();
        run.PoliciesJson.Should().BeNull();
    }

    [Theory]
    [InlineData("a => a.Equals(Acts.Read)", "action == T::Action::\\\"read\\\"")]
    [InlineData("a => a.Equals((Acts.Read))", "action == T::Action::\\\"read\\\"")]
    [InlineData("a => a.Equals(Colors.Red)", "action == T::Action::\\\"Red\\\"")]
    [InlineData("a => a.Equals(action: Acts.Approve)", "action == T::Action::\\\"approve\\\"")]
    [InlineData("a => a.Any()", "action,")]
    public void Cedar012_DoesNotFire_ForAConstantOrAnEnumMemberOfAnActionsType(string action, string expectedText)
    {
        var run = GeneratorHarness.Run(PolicySource(
            "[CedarPolicy] public static Policy P => Policy.Permit(principal: p => p.Any(), action: " + action + ", resource: r => r.Any());",
            extraTypes: "[CedarActions] public enum Colors { [CedarAction] Red }"));

        run.Diagnostics.Should().BeEmpty();
        run.PoliciesJson.Should().Contain(expectedText);
    }

    // ---- CEDAR006 for policy names ----------------------------------------------------------------------------

    [Fact]
    public void Cedar006_Fires_ForTwoPoliciesWithOnePinnedName_OnTheSecondDeclaration()
    {
        var run = GeneratorHarness.Run(PolicySource("""
            [CedarPolicy(Name = "same")] public const string One = "permit (principal, action, resource);";
            [CedarPolicy(Name = "same")] public const string Two = "forbid (principal, action, resource);";
            [CedarPolicy(Name = "same")] public const string Three = "forbid (principal, action, resource);";
            """));

        run.DiagnosticIds.Should().Equal("CEDAR006", "CEDAR006");
        run.Diagnostics[0].GetMessage().Should().Be("Policy name 'same' is declared more than once");
        run.Diagnostics.Select(d => SpanText(run, d)).Should().Equal("Two", "Three");
        run.HasFragment.Should().BeFalse();
        run.PoliciesJson.Should().BeNull();
    }

    [Fact]
    public void Cedar006_Fires_WhenAPinnedNameEqualsTheNameOfAnotherMember()
    {
        var run = GeneratorHarness.Run(PolicySource("""
            [CedarPolicy(Name = "Other")] public const string First = "permit (principal, action, resource);";
            [CedarPolicy] public const string Other = "forbid (principal, action, resource);";
            """));

        run.DiagnosticIds.Should().Equal("CEDAR006");
        SpanText(run, run.Diagnostics[0]).Should().Be("Other");
        run.Diagnostics[0].GetMessage().Should().Be("Policy name 'Other' is declared more than once");
    }

    [Fact]
    public void Cedar006_Fires_ForTwoMembersWithOneNameInDifferentClasses()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public static class One { [CedarPolicy] public const string Same = "permit (principal, action, resource);"; }
            public static class Two { [CedarPolicy] public const string Same = "forbid (principal, action, resource);"; }
            """));

        run.DiagnosticIds.Should().Equal("CEDAR006");
        run.Diagnostics[0].Location.GetLineSpan().StartLinePosition.Line.Should().Be(
            run.OutputCompilation.SyntaxTrees.Single().GetText().Lines.First(line => line.ToString().Contains("class Two")).LineNumber);
    }

    [Fact]
    public void Cedar006_ForPolicies_UsesFilePathThenPositionToPickTheOriginal()
    {
        var compilation = GeneratorHarness.CreateCompilation(new[]
        {
            ("B.cs", "using Oproto.Cedar;\n[assembly: CedarNamespace(\"T\")]\npublic static class InB { [CedarPolicy(Name = \"dup\")] public const string X = \"permit (principal, action, resource);\"; }"),
            ("A.cs", "using Oproto.Cedar;\npublic static class InA { [CedarPolicy(Name = \"dup\")] public const string Y = \"forbid (principal, action, resource);\"; }"),
        });
        var run = GeneratorHarness.Run(compilation);

        run.DiagnosticIds.Should().Equal("CEDAR006");
        run.Diagnostics[0].Location.GetLineSpan().Path.Should().Be("B.cs");
        SpanText(run, run.Diagnostics[0]).Should().Be("X");
    }

    [Fact]
    public void Cedar006_DoesNotFire_ForDistinctNames_AndPolicyNamesAreASeparateNameSpaceFromTypesAndActions()
    {
        var run = GeneratorHarness.Run(PolicySource("""
            [CedarPolicy(Name = "Invoice")] public const string AsTheEntity = "permit (principal, action, resource);";
            [CedarPolicy(Name = "read")] public const string AsTheAction = "forbid (principal, action, resource);";
            [CedarPolicy] public const string Plain = "forbid (principal, action, resource);";
            """));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        run.PoliciesJson.Should().Contain("\"name\": \"Invoice\"").And.Contain("\"name\": \"read\"").And.Contain("\"name\": \"Plain\"");
    }

    // ---- policies and the other diagnostics -------------------------------------------------------------------

    [Fact]
    public void Cedar001_Fires_ForAProjectWithOnlyPolicies_AndNoNamespace_OnTheFirstPolicy()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public static class Policies
            {
                [CedarPolicy] public const string First = "permit (principal, action, resource);";
                [CedarPolicy] public const string Second = "forbid (principal, action, resource);";
            }
            """, cedarNamespace: null));

        run.DiagnosticIds.Should().Equal("CEDAR001");
        SpanText(run, run.Diagnostics[0]).Should().Be("First");
        run.HasFragment.Should().BeFalse();
        run.PoliciesJson.Should().BeNull();
    }

    [Fact]
    public void AProjectWithOnlyPolicies_AndANamespace_EmitsASchemaWithEmptyEntityTypesAndTheManifest()
    {
        var run = GeneratorHarness.Run(Sources.Bare(
            "public static class Policies { [CedarPolicy] public const string First = \"permit (principal, action, resource);\"; }",
            "Only"));

        run.Diagnostics.Should().BeEmpty();
        run.HasFragment.Should().BeTrue();
        run.ActionNamesSource.Should().BeNull();
        using var document = System.Text.Json.JsonDocument.Parse(run.SchemaJson!);
        document.RootElement.GetProperty("Only").GetProperty("entityTypes").EnumerateObject().Should().BeEmpty();
        document.RootElement.GetProperty("Only").GetProperty("actions").EnumerateObject().Should().BeEmpty();
        run.PoliciesJson.Should().Contain("\"namespace\": \"Only\"").And.Contain("\"name\": \"First\"");
    }

    [Fact]
    public void APolicyWithAnError_SuppressesTheFragmentAndTheActionNames()
    {
        var run = GeneratorHarness.Run(PolicySource(
            "[CedarPolicy] public static Policy P => Policy.Permit(principal: p => p.Any(), action: a => a.Equals(\"read\"), resource: r => r.Any());"));

        run.DiagnosticIds.Should().Equal("CEDAR012");
        run.HasFragment.Should().BeFalse();
        run.ActionNamesSource.Should().BeNull();
        run.SchemaJson.Should().BeNull();
        run.PoliciesJson.Should().BeNull();
    }

    [Fact]
    public void AnyOtherCedarError_SuppressesTheManifestToo()
    {
        var run = GeneratorHarness.Run(PolicySource(
            "[CedarPolicy] public const string Fine = \"permit (principal, action, resource);\";",
            extraTypes: "[CedarEntity] public class Broken { [CedarAttribute] public double Weight { get; set; } }"));

        run.DiagnosticIds.Should().Equal("CEDAR002");
        run.HasFragment.Should().BeFalse();
        run.PoliciesJson.Should().BeNull();
    }

    [Fact]
    public void ACedarPolicyOnAnEnumMember_IsIgnored()
    {
        // [CedarPolicy] is allowed on every field, so an enum member compiles. The generator reads only the declarations
        // that its syntax predicate accepts, and an enum member is not one of them.
        var run = GeneratorHarness.Run(Sources.Bare("public enum Marker { [CedarPolicy] Member }"));

        run.Diagnostics.Should().BeEmpty();
        run.HasFragment.Should().BeFalse();
    }

    [Fact]
    public void APolicyCompilationError_ReportsADiagnosticInsteadOfThrowing()
    {
        // The conditions refer to a type that does not exist, and the call chain is incomplete.
        var run = GeneratorHarness.Run(PolicySource("""
            [CedarPolicy] public static Policy A => Policy.Permit(principal: p => p.Is<Nothing>(), action: a => a.Equals(Nothing.X), resource: r => r.Any()).When((p, r) => r.Foo == 1);
            [CedarPolicy] public static Policy B => Policy.Permit(principal: p =>, action: , resource: r => r.Any());
            [CedarPolicy] public static Policy C => Policy.Permit();
            [CedarPolicy] public static Policy D => Nothing.Build();
            [CedarPolicy] public static Policy E => Policy.Permit(principal: p => p.Any(), action: a => a.Any(), resource: r => r.Any()).When((p, r) => ;
            """));

        run.GeneratorException.Should().BeNull();
        run.DiagnosticIds.Where(id => id.StartsWith("CEDAR", StringComparison.Ordinal)).Should().NotBeEmpty();
        run.HasFragment.Should().BeFalse();
    }

    // ---- the generated CedarTypeNames --------------------------------------------------------------------------------
    private static string ConstantOf(GeneratorRun run, string metadataName, string member) =>
        (string)run.OutputCompilation.GetTypeByMetadataName(metadataName)!.GetMembers(member).OfType<IFieldSymbol>().Single().ConstantValue!;
    [Fact]
    public void TypeNames_AStubAndALocalTypeWithOneLastSegment_AreBothValid_AndTheStubMemberKeepsItsNamespace()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarExternal("Identity::User")] public sealed class UserRef { }
            [CedarEntity] public class User { [CedarAttribute] public string Name { get; set; } = ""; }
            """, "Billing"));
        run.Diagnostics.Should().BeEmpty();
        ConstantOf(run, "Oproto.Cedar.Generated.CedarTypeNames+Entities", "Identity_User").Should().Be("Identity::User");
        ConstantOf(run, "Oproto.Cedar.Generated.CedarTypeNames+Entities", "User").Should().Be("Billing::User");
        ConstantOf(run, "Oproto.Cedar.Generated.CedarTypeNames", "ActionType").Should().Be("Billing::Action");
    }
    [Fact]
    public void TypeNames_AnEntityNamedLikeTheCommonTypesClass_AndARecordNamedLikeTheEntitiesClass_AreValid()
    {
        var run = GeneratorHarness.Run(Sources.Bare("[CedarEntity] public class A { } [CedarRecord] public class B { } [CedarEntity] public class CommonTypes { } [CedarRecord] public class Entities { }"));
        // Each name is in the other nested class, so neither is a member named like its class.
        run.Diagnostics.Should().BeEmpty();
        run.TypeNamesSource.Should().NotBeNull();
    }
    [Fact]
    public void Cedar006_Fires_ForTwoStubsThatMapToOneMemberName_OnTheSecondDeclaration()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarExternal("A::B_C")] public sealed class First { }
            [CedarExternal("A_B::C")] public sealed class Second { }
            """));
        run.DiagnosticIds.Should().Equal("CEDAR006");
        run.Diagnostics[0].GetMessage().Should().Be("Entity type constant name 'A_B_C' is declared more than once");
        SpanText(run, run.Diagnostics[0]).Should().Be("Second");
        run.HasFragment.Should().BeFalse();
        run.TypeNamesSource.Should().BeNull();
    }
    [Fact]
    public void Cedar006_Fires_ForAStubAndALocalEntityWithOneMemberName()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarExternal("Identity::User")] public sealed class UserRef { }
            [CedarEntity] public class Identity_User { }
            """));
        run.DiagnosticIds.Should().Equal("CEDAR006");
        run.Diagnostics[0].GetMessage().Should().Be("Entity type constant name 'Identity_User' is declared more than once");
        run.TypeNamesSource.Should().BeNull();
    }
    [Theory]
    [InlineData("[CedarEntity] public class Entities { }", "Entity type constant name 'Entities' is declared more than once (a constant cannot have the name of its class)", "Entities")]
    [InlineData("[CedarRecord] public class CommonTypes { }", "Common type constant name 'CommonTypes' is declared more than once (a constant cannot have the name of its class)", "CommonTypes")]
    [InlineData("[CedarExternal(\"Org::X\")] public sealed class Stub { } [CedarEntity] public class Org_X { }", "Entity type constant name 'Org_X' is declared more than once", "Org_X")]
    public void Cedar006_Fires_ForATypeConstantNamedLikeItsClass_OrDeclaredTwice(string declarations, string message, string spanText)
    {
        var run = GeneratorHarness.Run(Sources.Bare(declarations));
        run.DiagnosticIds.Should().Equal("CEDAR006");
        run.Diagnostics[0].GetMessage().Should().Be(message);
        SpanText(run, run.Diagnostics[0]).Should().Be(spanText);
        run.HasFragment.Should().BeFalse();
        run.TypeNamesSource.Should().BeNull();
    }
    [Fact]
    public void TypeNames_ATypeDeclaredTwice_IsReportedOnceAsACedarTypeName()
    {
        var run = GeneratorHarness.Run(Sources.Bare("namespace One { [CedarEntity] public class Dup { } } namespace Two { [CedarEntity] public class Dup { } }"));
        run.DiagnosticIds.Should().Equal("CEDAR006");
        run.Diagnostics[0].GetMessage().Should().StartWith("Cedar type name ");
        run.TypeNamesSource.Should().BeNull();
    }
    [Fact]
    public void TypeNames_AreNotEmitted_WhenAnyCedarErrorExists()
    {
        var run = GeneratorHarness.Run(Sources.Bare("[CedarEntity] public class Fine { } [CedarEntity] public class Broken { [CedarAttribute] public double Weight { get; set; } }"));
        run.DiagnosticIds.Should().Equal("CEDAR002");
        run.TypeNamesSource.Should().BeNull();
        run = GeneratorHarness.Run(Sources.Bare("[CedarEntity] public class Fine { }", cedarNamespace: null));
        run.DiagnosticIds.Should().Equal("CEDAR001");
        run.TypeNamesSource.Should().BeNull();
    }
    [Fact]
    public void TypeNames_AreNotEmitted_ForAProjectWithOnlyActionsOrOnlyRawPolicies()
    {
        var actions = GeneratorHarness.Run(Sources.Bare("[CedarActions] public static class A { [CedarAction] public const string X = \"x\"; }", "Only"));
        actions.Diagnostics.Should().BeEmpty();
        actions.ActionNamesSource.Should().NotBeNull();
        actions.TypeNamesSource.Should().BeNull();
        var policies = GeneratorHarness.Run(Sources.Bare("public static class P { [CedarPolicy] public const string Allow = \"permit (principal, action, resource);\"; }", "Only"));
        policies.Diagnostics.Should().BeEmpty();
        policies.PoliciesJson.Should().NotBeNull();
        policies.TypeNamesSource.Should().BeNull();
    }
    [Fact]
    public void TypeNames_AProjectWithOnlyARecord_HasNoEntitiesClass()
    {
        var run = GeneratorHarness.Run(Sources.Bare("[CedarRecord] public class Marker { }", "Only"));
        run.Diagnostics.Should().BeEmpty();
        run.TypeNamesSource.Should().Contain("internal static class CommonTypes").And.NotContain("class Entities");
        ConstantOf(run, "Oproto.Cedar.Generated.CedarTypeNames+CommonTypes", "Marker").Should().Be("Only::Marker");
    }
    [Fact]
    public void TypeNames_AStubWithoutAQualifiedName_HasNoConstant_AndTheOutputStillCompiles()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarExternal("")] public sealed class Empty { }
            [CedarExternal("Plain")] public sealed class Unqualified { }
            [CedarExternal("Identity::User")] public sealed class UserRef { }
            """));
        run.TypeNamesSource.Should().NotBeNull();
        run.TypeNamesSource.Should().Contain("public const string Identity_User = ").And.NotContain("Plain").And.NotContain("string  =");
    }
}

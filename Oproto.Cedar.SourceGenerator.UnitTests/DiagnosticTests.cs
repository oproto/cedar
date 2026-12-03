using Microsoft.CodeAnalysis;
using Oproto.Cedar.SourceGenerator.Diagnostics;

namespace Oproto.Cedar.SourceGenerator.UnitTests;

/// <summary>For each of CEDAR001 to CEDAR007: cases that fire it and cases that do not.</summary>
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
        };

        descriptors.Select(d => d.Id).Should().Equal("CEDAR001", "CEDAR002", "CEDAR003", "CEDAR004", "CEDAR005", "CEDAR006", "CEDAR007");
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
    public void Cedar007_Fires_WhenOnlyAnInheritedPropertyIsMarked()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public class Base { [CedarAttribute] public string Name { get; set; } = ""; }
            public class Derived : Base { }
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
}

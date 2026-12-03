namespace Oproto.Cedar.SourceGenerator.UnitTests;

/// <summary>One row per row of the type mapping table in docs/design/README.md, plus nullability, overrides and nesting.</summary>
public class TypeMappingTests
{
    private const string StringType = "{\"type\":\"String\"}";
    private const string LongType = "{\"type\":\"Long\"}";
    private const string BooleanType = "{\"type\":\"Boolean\"}";

    // Maps one property of type `type` and returns the Cedar attribute as compact JSON. Every case also has to compile.
    private static string Map(string type, string attributeArguments = "")
    {
        var arguments = attributeArguments.Length == 0 ? string.Empty : "(" + attributeArguments + ")";
        var run = GeneratorHarness.Run(Sources.Subject("[CedarAttribute" + arguments + "] public " + type + " P { get; set; } = default!;"));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        run.SchemaJson.Should().NotBeNull();
        return Sources.EntityAttribute(run.SchemaJson!, "T", "Subject", "P");
    }

    [Theory]
    [InlineData("string", StringType)]
    [InlineData("Guid", StringType)]
    [InlineData("char", StringType)]
    [InlineData("Ulid", StringType)]
    [InlineData("bool", BooleanType)]
    [InlineData("int", LongType)]
    [InlineData("long", LongType)]
    [InlineData("short", LongType)]
    [InlineData("byte", LongType)]
    [InlineData("uint", LongType)]
    [InlineData("decimal", "{\"type\":\"Extension\",\"name\":\"decimal\"}")]
    [InlineData("DateTime", "{\"type\":\"Extension\",\"name\":\"datetime\"}")]
    [InlineData("DateTimeOffset", "{\"type\":\"Extension\",\"name\":\"datetime\"}")]
    [InlineData("DateOnly", "{\"type\":\"Extension\",\"name\":\"datetime\"}")]
    [InlineData("TimeSpan", "{\"type\":\"Extension\",\"name\":\"duration\"}")]
    [InlineData("IPAddress", "{\"type\":\"Extension\",\"name\":\"ipaddr\"}")]
    public void Scalars_MapAsInTheTable(string type, string expected) => Map(type).Should().Be(expected);

    [Theory]
    [InlineData("string[]", "{\"type\":\"Set\",\"element\":{\"type\":\"String\"}}")]
    [InlineData("List<int>", "{\"type\":\"Set\",\"element\":{\"type\":\"Long\"}}")]
    [InlineData("HashSet<string>", "{\"type\":\"Set\",\"element\":{\"type\":\"String\"}}")]
    [InlineData("IEnumerable<Guid>", "{\"type\":\"Set\",\"element\":{\"type\":\"String\"}}")]
    [InlineData("IReadOnlyList<long>", "{\"type\":\"Set\",\"element\":{\"type\":\"Long\"}}")]
    [InlineData("ICollection<bool>", "{\"type\":\"Set\",\"element\":{\"type\":\"Boolean\"}}")]
    [InlineData("int[][]", "{\"type\":\"Set\",\"element\":{\"type\":\"Set\",\"element\":{\"type\":\"Long\"}}}")]
    [InlineData("List<DateTimeOffset>", "{\"type\":\"Set\",\"element\":{\"type\":\"Extension\",\"name\":\"datetime\"}}")]
    [InlineData("List<Color>", "{\"type\":\"Set\",\"element\":{\"type\":\"String\"}}")]
    [InlineData("List<Level>", "{\"type\":\"Set\",\"element\":{\"type\":\"Long\"}}")]
    [InlineData("List<Customer>", "{\"type\":\"Set\",\"element\":{\"type\":\"Entity\",\"name\":\"T::Customer\"}}")]
    [InlineData("List<Address>", "{\"type\":\"Set\",\"element\":{\"type\":\"T::Address\"}}")]
    public void Collections_MapToSets(string type, string expected) => Map(type).Should().Be(expected);

    [Fact]
    public void StringIsNotACollection() => Map("string").Should().Be(StringType);

    [Fact]
    public void NullableElementsAreSetElementsOfTheUnderlyingType() =>
        Map("List<int?>").Should().Be("{\"type\":\"Set\",\"element\":{\"type\":\"Long\"}}");

    [Theory]
    [InlineData("int?", "{\"type\":\"Long\",\"required\":false}")]
    [InlineData("bool?", "{\"type\":\"Boolean\",\"required\":false}")]
    [InlineData("string?", "{\"type\":\"String\",\"required\":false}")]
    [InlineData("Ulid?", "{\"type\":\"String\",\"required\":false}")]
    [InlineData("Color?", "{\"type\":\"String\",\"required\":false}")]
    [InlineData("string[]?", "{\"type\":\"Set\",\"element\":{\"type\":\"String\"},\"required\":false}")]
    [InlineData("Customer?", "{\"type\":\"Entity\",\"name\":\"T::Customer\",\"required\":false}")]
    [InlineData("DateTimeOffset?", "{\"type\":\"Extension\",\"name\":\"datetime\",\"required\":false}")]
    public void NullableProperties_AreOptional(string type, string expected) => Map(type).Should().Be(expected);

    [Fact]
    public void NonNullableReferenceType_IsRequired() => Map("string").Should().NotContain("required");

    [Theory]
    [InlineData("Presence = CedarPresence.Optional", "string", "{\"type\":\"String\",\"required\":false}")]
    [InlineData("Presence = CedarPresence.Required", "string?", StringType)]
    [InlineData("Presence = CedarPresence.Required", "int?", LongType)]
    [InlineData("Presence = CedarPresence.Inferred", "string?", "{\"type\":\"String\",\"required\":false}")]
    [InlineData("Presence = CedarPresence.Optional", "int", "{\"type\":\"Long\",\"required\":false}")]
    public void Presence_OverridesNullability(string arguments, string type, string expected) => Map(type, arguments).Should().Be(expected);

    [Theory]
    [InlineData("Type = CedarType.String", StringType)]
    [InlineData("Type = CedarType.Long", LongType)]
    [InlineData("Type = CedarType.Boolean", BooleanType)]
    [InlineData("Type = CedarType.Decimal", "{\"type\":\"Extension\",\"name\":\"decimal\"}")]
    [InlineData("Type = CedarType.Datetime", "{\"type\":\"Extension\",\"name\":\"datetime\"}")]
    [InlineData("Type = CedarType.Duration", "{\"type\":\"Extension\",\"name\":\"duration\"}")]
    [InlineData("Type = CedarType.IpAddr", "{\"type\":\"Extension\",\"name\":\"ipaddr\"}")]
    public void TypeOverride_NamesTheCedarTypeOfACustomValueObject(string arguments, string expected) =>
        Map("Custom", arguments).Should().Be(expected);

    [Fact]
    public void TypeOverride_Inferred_MapsFromThePropertyType() =>
        Map("int", "Type = CedarType.Inferred").Should().Be(LongType);

    [Fact]
    public void TypeOverride_ReplacesTheInferredType() =>
        Map("int", "Type = CedarType.String").Should().Be(StringType);

    [Fact]
    public void TypeOverride_SilencesTheUnsupportedTypeError() =>
        Map("double", "Type = CedarType.Decimal").Should().Be("{\"type\":\"Extension\",\"name\":\"decimal\"}");

    [Fact]
    public void TypeOverride_StillFollowsNullabilityForPresence() =>
        Map("Custom?", "Type = CedarType.String").Should().Be("{\"type\":\"String\",\"required\":false}");

    [Theory]
    [InlineData("Color", StringType)]
    [InlineData("Level", LongType)]
    public void Enums_MapToTheDeclaredRepresentation(string type, string expected) => Map(type).Should().Be(expected);

    [Fact]
    public void EntityTypedProperty_IsAnEntityReference_NotANestedRecord() =>
        Map("Customer").Should().Be("{\"type\":\"Entity\",\"name\":\"T::Customer\"}");

    [Fact]
    public void ExternalStubTypedProperty_IsAnEntityReferenceToTheStubName() =>
        Map("TenantRef").Should().Be("{\"type\":\"Entity\",\"name\":\"Identity::Tenant\"}");

    [Fact]
    public void RecordTypedProperty_IsACommonTypeReference() =>
        Map("Address").Should().Be("{\"type\":\"T::Address\"}");

    [Fact]
    public void OtherSourceClass_IsAnInlineRecordOfItsMarkedProperties() =>
        Map("Money").Should().Be(
            "{\"type\":\"Record\",\"attributes\":{\"Amount\":{\"type\":\"Extension\",\"name\":\"decimal\"},\"Currency\":{\"type\":\"String\"}}}");

    [Fact]
    public void UlidWithoutAPackage_IsMatchedByTypeName()
    {
        // The test source declares `namespace System { public readonly struct Ulid { } }` as the stand-in for the NuGet type.
        var run = GeneratorHarness.Run(Sources.Bare("""
            namespace System { public readonly struct Ulid { } }
            [CedarEntity] public class Thing { [CedarAttribute] public Ulid Id { get; set; } }
            """));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        Sources.EntityAttribute(run.SchemaJson!, "T", "Thing", "Id").Should().Be(StringType);
    }

    [Fact]
    public void UlidInTheGlobalNamespace_IsMatchedByTypeName()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            public readonly struct Ulid { }
            [CedarEntity] public class Thing { [CedarAttribute] public Ulid Id { get; set; } }
            """));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        Sources.EntityAttribute(run.SchemaJson!, "T", "Thing", "Id").Should().Be(StringType);
    }

    [Fact]
    public void UlidInAnotherNamespace_IsNotMatched_AndAnEmptyLocalStructIsCedar007()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            namespace Other { public readonly struct Ulid { } }
            [CedarEntity] public class Thing { [CedarAttribute] public Other.Ulid Id { get; set; } }
            """));

        // A struct of this project that is not in the table is not a String. It has no [CedarAttribute] property, so CEDAR007.
        run.DiagnosticIds.Should().Equal("CEDAR007");
        run.HasFragment.Should().BeFalse();
    }

    [Fact]
    public void InlineRecords_AreRecursive_AndNeverExportUnmarkedProperties()
    {
        var run = GeneratorHarness.Run(Sources.Bare("""
            [CedarEntity] public class Outer { [CedarAttribute] public Middle Mid { get; set; } = new(); }
            public class Middle { [CedarAttribute] public Inner? In { get; set; } public string NotMarked { get; set; } = ""; }
            public struct Inner { [CedarAttribute] public int Depth { get; set; } }
            """));

        run.Diagnostics.Should().BeEmpty();
        run.CompilationErrors.Should().BeEmpty();
        Sources.EntityAttribute(run.SchemaJson!, "T", "Outer", "Mid").Should().Be(
            "{\"type\":\"Record\",\"attributes\":{\"In\":{\"type\":\"Record\",\"attributes\":{\"Depth\":{\"type\":\"Long\"}},\"required\":false}}}");
    }

    [Fact]
    public void ExactlyTheTableMaps_NothingElseIsSilentlyMappedToAString()
    {
        // The error cases are in DiagnosticTests. This guards that unlisted .NET types are not mapped as a side effect.
        foreach (var type in new[] { "double", "float", "ulong", "sbyte", "ushort", "object", "TimeOnly", "Uri", "Dictionary<string, int>" })
        {
            var run = GeneratorHarness.Run(Sources.Subject("[CedarAttribute] public " + type + " P { get; set; } = default!;"));
            run.DiagnosticIds.Should().Equal(new[] { "CEDAR002" }, type + " is not in the mapping table");
            run.HasFragment.Should().BeFalse();
        }
    }
}

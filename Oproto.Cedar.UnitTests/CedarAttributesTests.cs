using System.Reflection;

namespace Oproto.Cedar.UnitTests;

public class CedarAttributesTests
{
    private static AttributeUsageAttribute Usage(Type type) =>
        type.GetCustomAttributes(typeof(AttributeUsageAttribute), false).Cast<AttributeUsageAttribute>().Single();

    [Theory]
    [InlineData(typeof(CedarNamespaceAttribute), AttributeTargets.Assembly, false, true)]
    [InlineData(typeof(CedarEntityAttribute), AttributeTargets.Class | AttributeTargets.Struct, false, false)]
    [InlineData(typeof(CedarAttributeAttribute), AttributeTargets.Property, false, true)]
    [InlineData(typeof(CedarEnumAttribute), AttributeTargets.Enum, false, true)]
    [InlineData(typeof(CedarRecordAttribute), AttributeTargets.Class | AttributeTargets.Struct, false, true)]
    [InlineData(typeof(CedarExternalAttribute), AttributeTargets.Class | AttributeTargets.Struct, false, true)]
    public void Attribute_IsSealedInNamespaceWithExpectedUsage(Type type, AttributeTargets targets, bool allowMultiple, bool inherited)
    {
        type.IsSealed.Should().BeTrue();
        type.Namespace.Should().Be("Oproto.Cedar");
        var usage = Usage(type);
        usage.ValidOn.Should().Be(targets);
        usage.AllowMultiple.Should().Be(allowMultiple);
        usage.Inherited.Should().Be(inherited);
    }

    [Fact]
    public void ConstructorValues_RoundTrip()
    {
        new CedarNamespaceAttribute("Billing").Name.Should().Be("Billing");
        new CedarExternalAttribute("Identity::Tenant").Name.Should().Be("Identity::Tenant");
        new CedarEnumAttribute(CedarEnumRepresentation.Long).Representation.Should().Be(CedarEnumRepresentation.Long);
    }

    [Fact]
    public void Defaults_AreInferredOrNull()
    {
        var entity = new CedarEntityAttribute();
        entity.MemberOf.Should().BeNull();
        entity.From.Should().BeNull();
        var attribute = new CedarAttributeAttribute();
        attribute.Name.Should().BeNull();
        attribute.Type.Should().Be(CedarType.Inferred);
        attribute.Presence.Should().Be(CedarPresence.Inferred);
        ((int)CedarType.Inferred).Should().Be(0);
        ((int)CedarPresence.Inferred).Should().Be(0);
    }

    [CedarEntity(MemberOf = typeof(TypeParent), From = typeof(TypeParent))]
    private sealed class TypeChild
    {
    }

    [CedarEntity(MemberOf = "Identity::Tenant")]
    private sealed class StringChild
    {
    }

    private sealed class TypeParent
    {
    }

    [Fact]
    public void MemberOf_AcceptsTypeAndString()
    {
        var typed = typeof(TypeChild).GetCustomAttribute<CedarEntityAttribute>()!;
        typed.MemberOf.Should().Be(typeof(TypeParent));
        typed.From.Should().Be(typeof(TypeParent));
        typeof(StringChild).GetCustomAttribute<CedarEntityAttribute>()!.MemberOf.Should().Be("Identity::Tenant");
    }

    [Fact]
    public void Enums_HaveExpectedMembers()
    {
        Enum.GetNames<CedarEnumRepresentation>().Should().Equal("String", "Long");
        Enum.GetNames<CedarType>().Should().Equal("Inferred", "String", "Long", "Boolean", "Decimal", "Datetime", "Duration", "IpAddr");
        Enum.GetNames<CedarPresence>().Should().Equal("Inferred", "Required", "Optional");
    }
}

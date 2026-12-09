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
    [InlineData(typeof(CedarActionsAttribute), AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum, false, false)]
    [InlineData(typeof(CedarActionAttribute), AttributeTargets.Field, false, false)]
    [InlineData(typeof(CedarPolicyAttribute), AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method, false, false)]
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
        var actions = new CedarActionsAttribute();
        actions.Principal.Should().BeNull();
        actions.Resource.Should().BeNull();
        actions.Principals.Should().BeNull();
        actions.Resources.Should().BeNull();
        actions.Context.Should().BeNull();
        var action = new CedarActionAttribute();
        action.Principal.Should().BeNull();
        action.Resource.Should().BeNull();
        action.Principals.Should().BeNull();
        action.Resources.Should().BeNull();
        action.Context.Should().BeNull();
        var policy = new CedarPolicyAttribute();
        policy.Name.Should().BeNull();
        policy.Description.Should().BeNull();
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

    [CedarActions(Principal = typeof(TypeParent), Resource = typeof(StringChild), Context = typeof(TypeChild))]
    private static class ActionContainer
    {
        [CedarAction(Resource = typeof(TypeParent))]
        public const string Read = "read";
        [CedarAction(Principals = new[] { typeof(TypeParent), typeof(TypeChild) }, Resources = new[] { typeof(StringChild) })]
        public const string Several = "several";
    }
    [CedarActions(Principals = new[] { typeof(TypeParent) }, Resources = new[] { typeof(StringChild), typeof(TypeChild) })]
    private static class PluralContainer { }

    [CedarPolicy(Name = "pinned", Description = "text")]
    private const string RawPolicy = "permit (principal, action, resource);";

    [Fact]
    public void ActionAndPolicyAttributes_KeepTheirNamedValues()
    {
        var container = typeof(ActionContainer).GetCustomAttribute<CedarActionsAttribute>()!;
        container.Principal.Should().Be(typeof(TypeParent));
        container.Resource.Should().Be(typeof(StringChild));
        container.Context.Should().Be(typeof(TypeChild));
        var action = typeof(ActionContainer).GetField(nameof(ActionContainer.Read))!.GetCustomAttribute<CedarActionAttribute>()!;
        action.Resource.Should().Be(typeof(TypeParent));
        action.Principal.Should().BeNull();
        action.Principals.Should().BeNull();
        var several = typeof(ActionContainer).GetField(nameof(ActionContainer.Several))!.GetCustomAttribute<CedarActionAttribute>()!;
        several.Principals.Should().Equal(typeof(TypeParent), typeof(TypeChild));
        several.Resources.Should().Equal(typeof(StringChild));
        several.Principal.Should().BeNull();
        var plural = typeof(PluralContainer).GetCustomAttribute<CedarActionsAttribute>()!;
        plural.Principals.Should().Equal(typeof(TypeParent));
        plural.Resources.Should().Equal(typeof(StringChild), typeof(TypeChild));
        plural.Resource.Should().BeNull();
        var policy = typeof(CedarAttributesTests)
            .GetField(nameof(RawPolicy), BindingFlags.NonPublic | BindingFlags.Static)!
            .GetCustomAttribute<CedarPolicyAttribute>()!;
        policy.Name.Should().Be("pinned");
        policy.Description.Should().Be("text");
    }
}

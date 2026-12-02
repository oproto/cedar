namespace Oproto.Cedar.UnitTests;

public class CedarPlaceholderAttributeTests
{
    [Fact]
    public void AttributeIsSealedAndTargetsClasses()
    {
        var type = typeof(CedarPlaceholderAttribute);

        type.IsSealed.Should().BeTrue();
        type.Namespace.Should().Be("Oproto.Cedar");
        var usage = type.GetCustomAttributes(typeof(AttributeUsageAttribute), false)
            .Cast<AttributeUsageAttribute>().Single();
        usage.ValidOn.Should().Be(AttributeTargets.Class);
    }
}

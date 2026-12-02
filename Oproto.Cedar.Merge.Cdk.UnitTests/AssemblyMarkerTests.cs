namespace Oproto.Cedar.Merge.Cdk.UnitTests;

public class AssemblyMarkerTests
{
    [Fact]
    public void AssemblyNameMatchesProjectName()
    {
        typeof(AssemblyMarker).Assembly.GetName().Name.Should().Be("Oproto.Cedar.Merge.Cdk");
    }
}

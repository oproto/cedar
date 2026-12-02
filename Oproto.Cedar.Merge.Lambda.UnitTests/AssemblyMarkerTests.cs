namespace Oproto.Cedar.Merge.Lambda.UnitTests;

public class AssemblyMarkerTests
{
    [Fact]
    public void AssemblyNameMatchesProjectName()
    {
        typeof(AssemblyMarker).Assembly.GetName().Name.Should().Be("Oproto.Cedar.Merge.Lambda");
    }
}

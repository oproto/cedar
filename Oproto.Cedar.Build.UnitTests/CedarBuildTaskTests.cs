using Oproto.Cedar.Build;

namespace Oproto.Cedar.Build.UnitTests;

public class CedarBuildTaskTests
{
    [Fact]
    public void ExecuteReturnsTrue()
    {
        new CedarBuildTask().Execute().Should().BeTrue();
    }
}

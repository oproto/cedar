using Oproto.Cedar.Merge.Tool;

namespace Oproto.Cedar.Merge.Tool.UnitTests;

public class ProgramTests
{
    [Fact]
    public void VersionPrintsAVersionAndReturnsZero()
    {
        var output = new StringWriter();
        var error = new StringWriter();

        var exitCode = Program.Run(new[] { "--version" }, output, error);

        exitCode.Should().Be(0);
        output.ToString().Trim().Should().NotBeEmpty();
        error.ToString().Should().BeEmpty();
    }

    [Fact]
    public void UnknownArgumentWritesToErrorAndReturnsOne()
    {
        var output = new StringWriter();
        var error = new StringWriter();

        var exitCode = Program.Run(new[] { "bogus" }, output, error);

        exitCode.Should().Be(1);
        error.ToString().Should().NotBeEmpty();
        output.ToString().Should().BeEmpty();
    }
}

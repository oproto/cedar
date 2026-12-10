using Oproto.Cedar.Merge.Tool;

namespace Oproto.Cedar.Merge.Tool.UnitTests;

public class ProgramTests
{
    [Fact]
    public void VersionPrintsAVersionAndReturnsZero()
    {
        var result = Tool.Run("--version");

        result.ExitCode.Should().Be(0);
        result.Output.Trim().Should().NotBeEmpty();
        result.Error.Should().BeEmpty();
    }

    [Fact]
    public void UnknownArgumentWritesToErrorAndReturnsTwo()
    {
        var result = Tool.Run("bogus");

        result.ExitCode.Should().Be(2);
        result.Error.Should().StartWith("error: ").And.Contain("bogus");
        result.Output.Should().BeEmpty();
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("-h")]
    [InlineData("merge", "--help")]
    [InlineData("merge", "-h")]
    public void HelpListsEveryOptionTheExitCodesAndTheConfigKeys(params string[] args)
    {
        var result = Tool.Run(args);

        result.ExitCode.Should().Be(0);
        result.Error.Should().BeEmpty();
        foreach (var option in new[]
        {
            "--input", "--config", "--exclude", "--profile", "--output-dir", "--schema-out", "--policies-out",
            "--report-out", "--put-schema-out", "--max-schema-bytes", "--max-namespaces", "--max-policy-bytes",
            "--max-templates", "--max-policy-name-length", "maxPolicyNameLength", "--schema-size-warning-percent", "schemaSizeWarningPercent", "--cedar-validate", "--cedar-path", "--help", "--version",
            "Exit codes", "\"inputs\"", "\"sources\"", "\"limits\"", "\"cedar\"", "docs/merge/cli.md",
        })
        {
            result.Output.Should().Contain(option);
        }
    }

    [Fact]
    public void NoArgumentsPrintsHelp()
    {
        var result = Tool.Run();

        result.ExitCode.Should().Be(0);
        result.Output.Should().Contain("Usage:");
    }
    [Fact]
    public void TheConfigExampleOfTheHelpTextIsAcceptedByTheConfigReader()
    {
        var help = Tool.Run("--help").Output;
        var start = help.IndexOf("{ \"profile\"", StringComparison.Ordinal);
        var end = help.IndexOf("See docs/merge/cli.md", StringComparison.Ordinal);
        start.Should().BeGreaterThan(-1);
        end.Should().BeGreaterThan(start);
        LoadConfig(help.Substring(start, end - start));
    }

    [Fact]
    public void TheConfigExampleOfTheCliPageIsAcceptedByTheConfigReader()
    {
        var directory = AppContext.BaseDirectory;
        while (directory != null && !File.Exists(Path.Combine(directory, "Oproto.Cedar.sln")) && !File.Exists(Path.Combine(directory, "Oproto.Cedar.slnx")))
        {
            directory = Path.GetDirectoryName(directory);
        }
        directory.Should().NotBeNull();
        var page = File.ReadAllText(Path.Combine(directory!, "docs", "merge", "cli.md"));
        var heading = page.IndexOf("## The config file", StringComparison.Ordinal);
        var open = page.IndexOf("```json", heading, StringComparison.Ordinal) + "```json".Length;
        var close = page.IndexOf("```", open, StringComparison.Ordinal);
        heading.Should().BeGreaterThan(-1);
        LoadConfig(page.Substring(open, close - open));
    }

    private static void LoadConfig(string json)
    {
        using var folder = new TempFolder();
        var path = folder.Write("cfg.json", json);
        var config = Oproto.Cedar.Merge.Tool.Configuration.MergeConfig.Load(path);
        config.Profile.Should().Be("verified-permissions");
    }
}

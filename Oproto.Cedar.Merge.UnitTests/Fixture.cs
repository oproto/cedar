namespace Oproto.Cedar.Merge.UnitTests;

internal static class Fixture
{
    public static string Root => Path.Combine(AppContext.BaseDirectory, "Fixtures", "sample");

    public static string GoldenPath(string name) => Path.Combine(AppContext.BaseDirectory, "Golden", name);

    /// <summary>The two sample sources (billing, identity), found the way the tool finds them.</summary>
    public static IReadOnlyList<FragmentSource> Load()
    {
        var discovery = FragmentFolder.Discover(Root, null);
        discovery.Diagnostics.Should().BeEmpty();
        discovery.Sources.Select(s => s.Name).Should().Equal("billing", "identity");
        return discovery.Sources;
    }

    /// <summary>The text of a golden file as the library writes it: LF line endings and no trailing newline.</summary>
    public static string Golden(string name) =>
        File.ReadAllText(GoldenPath(name)).ReplaceLineEndings("\n").TrimEnd('\n');
}

using Oproto.Cedar.Merge.Internal;

namespace Oproto.Cedar.Merge.UnitTests;

public class GlobMatcherTests
{
    [Theory]
    [InlineData("a.json", "a.json", true)]
    [InlineData("a.json", "b.json", false)]
    [InlineData("*.json", "a.json", true)]
    [InlineData("*.json", "dir/a.json", false)]
    [InlineData("dir/*.json", "dir/a.json", true)]
    [InlineData("dir/*.json", "dir/sub/a.json", false)]
    [InlineData("a?c", "abc", true)]
    [InlineData("a?c", "ac", false)]
    [InlineData("a?c", "a/c", false)]
    [InlineData("**", "a/b/c.json", true)]
    [InlineData("**/obj/**", "obj/a.json", true)]
    [InlineData("**/obj/**", "x/y/obj/a.json", true)]
    [InlineData("**/obj/**", "x/y/object/a.json", false)]
    [InlineData("**/*.json", "a.json", true)]
    [InlineData("**/*.json", "a/b/c.json", true)]
    [InlineData("a/**/z", "a/z", true)]
    [InlineData("a/**/z", "a/b/c/z", true)]
    [InlineData("a/**/z", "a/b/c/y", false)]
    [InlineData("a*b*c", "aXXbYYc", true)]
    [InlineData("a*b*c", "aXXbYY", false)]
    [InlineData("*", "", true)]
    [InlineData("A.json", "a.json", false)]
    public void MatchesLikeAGlob(string pattern, string path, bool expected)
    {
        GlobMatcher.IsMatch(pattern, path).Should().Be(expected);
    }
}

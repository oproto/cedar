namespace Oproto.Cedar.Merge.Internal;

/// <summary>
/// Matches a forward-slash path against a glob. <c>*</c> matches any run of characters inside one path segment,
/// <c>?</c> one character inside a segment, and a segment that is exactly <c>**</c> matches any number of segments
/// (also none). The comparison is ordinal and case-sensitive.
/// </summary>
internal static class GlobMatcher
{
    public static bool IsMatch(string pattern, string path)
    {
        var patternSegments = pattern.Split('/');
        var pathSegments = path.Split('/');
        return MatchSegments(patternSegments, 0, pathSegments, 0);
    }

    private static bool MatchSegments(string[] pattern, int p, string[] path, int s)
    {
        while (p < pattern.Length)
        {
            if (pattern[p] == "**")
            {
                // Collapse repeated "**" and try every split point.
                while (p + 1 < pattern.Length && pattern[p + 1] == "**")
                {
                    p++;
                }

                if (p == pattern.Length - 1)
                {
                    return true;
                }

                for (var skip = s; skip <= path.Length; skip++)
                {
                    if (MatchSegments(pattern, p + 1, path, skip))
                    {
                        return true;
                    }
                }

                return false;
            }

            if (s >= path.Length || !MatchSegment(pattern[p], path[s]))
            {
                return false;
            }

            p++;
            s++;
        }

        return s == path.Length;
    }

    private static bool MatchSegment(string pattern, string text)
    {
        // Iterative wildcard match with backtracking to the last '*'.
        int pi = 0, ti = 0, star = -1, mark = 0;
        while (ti < text.Length)
        {
            if (pi < pattern.Length && (pattern[pi] == '?' || pattern[pi] == text[ti]) && pattern[pi] != '*')
            {
                pi++;
                ti++;
            }
            else if (pi < pattern.Length && pattern[pi] == '*')
            {
                star = pi++;
                mark = ti;
            }
            else if (star >= 0)
            {
                pi = star + 1;
                ti = ++mark;
            }
            else
            {
                return false;
            }
        }

        while (pi < pattern.Length && pattern[pi] == '*')
        {
            pi++;
        }

        return pi == pattern.Length;
    }
}

namespace HwoodiwissReverseProxy.Features.BotDefence.Detection;

/// <summary>
/// Glob matcher over normalised (lower-case) paths. <c>*</c> matches within a segment, <c>**</c> matches across segments,
/// and <c>**/</c> also matches zero segments. A trailing <c>/**</c> also matches the directory itself.
/// </summary>
internal sealed class PathMatcher
{
    private readonly string[] _patterns;

    public PathMatcher(IEnumerable<string> patterns)
    {
        var expanded = new List<string>();
        foreach (var pattern in patterns)
        {
            var lower = pattern.ToLowerInvariant();
            expanded.Add(lower);

            if (lower.EndsWith("/**", StringComparison.Ordinal) && lower.Length > 3)
            {
                expanded.Add(lower[..^3]);
            }
        }

        _patterns = [.. expanded];
    }

    public bool IsEmpty => _patterns.Length == 0;

    public bool IsMatch(string normalisedPath)
    {
        foreach (var pattern in _patterns)
        {
            if (Match(pattern, normalisedPath))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Match(ReadOnlySpan<char> pattern, ReadOnlySpan<char> text)
    {
        if (pattern.IsEmpty)
        {
            return text.IsEmpty;
        }

        if (pattern.StartsWith("**/"))
        {
            var rest = pattern[3..];
            if (Match(rest, text))
            {
                return true;
            }

            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] == '/' && Match(rest, text[(i + 1)..]))
                {
                    return true;
                }
            }

            return false;
        }

        if (pattern.StartsWith("**"))
        {
            var rest = pattern[2..];
            for (var i = 0; i <= text.Length; i++)
            {
                if (Match(rest, text[i..]))
                {
                    return true;
                }
            }

            return false;
        }

        if (pattern[0] == '*')
        {
            var rest = pattern[1..];
            for (var i = 0; i <= text.Length; i++)
            {
                if (Match(rest, text[i..]))
                {
                    return true;
                }

                if (i < text.Length && text[i] == '/')
                {
                    break;
                }
            }

            return false;
        }

        if (text.IsEmpty || pattern[0] != text[0])
        {
            return false;
        }

        return Match(pattern[1..], text[1..]);
    }
}

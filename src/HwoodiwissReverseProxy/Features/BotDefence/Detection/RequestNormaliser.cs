namespace HwoodiwissReverseProxy.Features.BotDefence.Detection;

internal static class RequestNormaliser
{
    private const int MaxPathLength = 2048;

    public static string NormalisePath(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return "/";
        }

        var working = path.Length > MaxPathLength ? path[..MaxPathLength] : path;

        // Kestrel has already decoded once; decode again to defeat double-encoding.
        for (var pass = 0; pass < 2 && working.Contains('%'); pass++)
        {
            working = Uri.UnescapeDataString(working);
        }

        working = working.Replace('\\', '/').Replace("\0", string.Empty, StringComparison.Ordinal);

        var segments = new List<string>();
        foreach (var rawSegment in working.Split('/'))
        {
            var semicolon = rawSegment.IndexOf(';', StringComparison.Ordinal);
            var segment = semicolon >= 0 ? rawSegment[..semicolon] : rawSegment;

            if (segment.Length == 0 || segment == ".")
            {
                continue;
            }

            if (segment == "..")
            {
                if (segments.Count > 0)
                {
                    segments.RemoveAt(segments.Count - 1);
                }

                continue;
            }

            segments.Add(segment);
        }

        return "/" + string.Join('/', segments).ToLowerInvariant();
    }
}

namespace HwoodiwissReverseProxy.Features.BotDefence.Detection;

internal readonly record struct DetectionResult(bool IsHostile, string? Reason)
{
    public static DetectionResult Clean { get; } = new(false, null);

    public static DetectionResult Hostile(string reason) => new(true, reason);
}

internal static class ThreatDetector
{
    public static DetectionResult Detect(DetectionPolicy policy, string normalisedPath, string? userAgent)
    {
        if (!policy.Enabled || policy.Allowed.IsMatch(normalisedPath))
        {
            return DetectionResult.Clean;
        }

        if (policy.Blocked.IsMatch(normalisedPath))
        {
            return DetectionResult.Hostile("path");
        }

        if (!string.IsNullOrEmpty(userAgent))
        {
            foreach (var fragment in policy.UserAgentFragments)
            {
                if (userAgent.Contains(fragment, StringComparison.OrdinalIgnoreCase))
                {
                    return DetectionResult.Hostile("user-agent");
                }
            }
        }

        return DetectionResult.Clean;
    }
}

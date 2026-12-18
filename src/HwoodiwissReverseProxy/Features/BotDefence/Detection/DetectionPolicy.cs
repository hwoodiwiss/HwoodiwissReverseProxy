namespace HwoodiwissReverseProxy.Features.BotDefence.Detection;

internal readonly record struct StrikeSettings(int Threshold, TimeSpan Window, TimeSpan CoolDown);

internal sealed class DetectionPolicy
{
    public required string Name { get; init; }

    public required bool Enabled { get; init; }

    public required PathMatcher Blocked { get; init; }

    public required PathMatcher Allowed { get; init; }

    public required string[] UserAgentFragments { get; init; }

    public required string? StrategyName { get; init; }

    public required StrikeSettings Strikes { get; init; }

    public static DetectionPolicy Create(string name, PolicyOptions options)
    {
        var blocked = new List<string>(options.Paths);
        foreach (var preset in options.PathPresets)
        {
            if (PathPresets.TryGet(preset, out var patterns))
            {
                blocked.AddRange(patterns);
            }
        }

        return new DetectionPolicy
        {
            Name = name,
            Enabled = options.Enabled,
            Blocked = new PathMatcher(blocked),
            Allowed = new PathMatcher(options.AllowPaths),
            UserAgentFragments = [.. options.UserAgents.Select(static ua => ua.ToLowerInvariant())],
            StrategyName = options.Strategy,
            Strikes = new StrikeSettings(options.Strikes.Threshold, options.Strikes.Window, options.Strikes.CoolDown),
        };
    }
}

namespace HwoodiwissReverseProxy.Features.BotDefence.Detection;

internal readonly record struct ResolvedAssignment(string Policy, string? Strategy);

/// <summary>Resolves the policy for a request. Precedence: route, then cluster, then host, then the default policy.</summary>
internal sealed class AssignmentResolver
{
    private readonly ResolvedAssignment _default;
    private readonly Dictionary<string, ResolvedAssignment> _routes;
    private readonly Dictionary<string, ResolvedAssignment> _clusters;
    private readonly Dictionary<string, ResolvedAssignment> _exactHosts;
    private readonly (string Suffix, ResolvedAssignment Assignment)[] _wildcardHosts;

    public AssignmentResolver(string defaultPolicy, AssignmentsOptions assignments)
    {
        _default = new ResolvedAssignment(defaultPolicy, null);
        _routes = Convert(assignments.Routes);
        _clusters = Convert(assignments.Clusters);

        _exactHosts = new Dictionary<string, ResolvedAssignment>(StringComparer.OrdinalIgnoreCase);
        var wildcards = new List<(string, ResolvedAssignment)>();
        foreach (var (pattern, assignment) in assignments.Hosts)
        {
            var resolved = new ResolvedAssignment(assignment.Policy!, assignment.Strategy);
            if (pattern.StartsWith("*.", StringComparison.Ordinal))
            {
                wildcards.Add((pattern[1..], resolved));
            }
            else
            {
                _exactHosts[NormaliseHost(pattern)] = resolved;
            }
        }

        _wildcardHosts = [.. wildcards.OrderByDescending(static w => w.Item1.Length)];
    }

    public ResolvedAssignment Resolve(string? routeId, string? clusterId, string? host)
    {
        if (routeId is not null && _routes.TryGetValue(routeId, out var route))
        {
            return route;
        }

        if (clusterId is not null && _clusters.TryGetValue(clusterId, out var cluster))
        {
            return cluster;
        }

        if (!string.IsNullOrEmpty(host))
        {
            var normalised = NormaliseHost(host);
            if (_exactHosts.TryGetValue(normalised, out var exact))
            {
                return exact;
            }

            foreach (var (suffix, assignment) in _wildcardHosts)
            {
                if (normalised.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    return assignment;
                }
            }
        }

        return _default;
    }

    private static string NormaliseHost(string host) => host.TrimEnd('.').ToLowerInvariant();

    private static Dictionary<string, ResolvedAssignment> Convert(Dictionary<string, AssignmentOptions> source)
    {
        var result = new Dictionary<string, ResolvedAssignment>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in source)
        {
            result[key] = new ResolvedAssignment(value.Policy!, value.Strategy);
        }

        return result;
    }
}

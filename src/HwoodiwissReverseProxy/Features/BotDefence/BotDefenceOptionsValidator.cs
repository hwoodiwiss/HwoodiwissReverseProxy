using HwoodiwissReverseProxy.Features.BotDefence.Detection;
using HwoodiwissReverseProxy.Features.BotDefence.Tracking;
using Microsoft.Extensions.Options;

namespace HwoodiwissReverseProxy.Features.BotDefence;

internal sealed class BotDefenceOptionsValidator : IValidateOptions<BotDefenceOptions>
{
    private const int MaxGarbageBytes = 10 * 1024 * 1024;

    public ValidateOptionsResult Validate(string? name, BotDefenceOptions options)
    {
        if (!options.Enabled)
        {
            return ValidateOptionsResult.Success;
        }

        var errors = new List<string>();

        PolicyOptions? defaultPolicy = null;
        if (string.IsNullOrWhiteSpace(options.DefaultPolicy) || !options.Policies.TryGetValue(options.DefaultPolicy, out defaultPolicy))
        {
            errors.Add($"DefaultPolicy '{options.DefaultPolicy}' must name a configured policy.");
        }
        else if (!defaultPolicy.Enabled)
        {
            errors.Add("DefaultPolicy must refer to an enabled policy, otherwise unmatched requests are never inspected.");
        }

        foreach (var (policyName, policy) in options.Policies)
        {
            ValidatePolicy(policyName, policy, options, errors);
        }

        foreach (var (strategyName, strategy) in options.Strategies)
        {
            ValidateStrategy(strategyName, strategy, errors);
        }

        ValidateAssignments("Routes", options.Assignments.Routes, options, errors);
        ValidateAssignments("Clusters", options.Assignments.Clusters, options, errors);
        ValidateAssignments("Hosts", options.Assignments.Hosts, options, errors);

        foreach (var host in options.Assignments.Hosts.Keys)
        {
            if (!IsValidHostPattern(host))
            {
                errors.Add($"Assignments:Hosts:'{host}' is not a valid host pattern. Use an exact host or '*.example.com'.");
            }
        }

        if (options.Limits.MaxConcurrentTarpits < 1 || options.Limits.MaxTarpitsPerClient < 1 || options.Limits.MaxTrackedClients < 1)
        {
            errors.Add("Limits values must all be at least 1.");
        }

        if (!string.IsNullOrWhiteSpace(options.Clients.IpHeader) && !IsValidHeaderName(options.Clients.IpHeader.Trim()))
        {
            errors.Add($"Clients:IpHeader '{options.Clients.IpHeader}' is not a valid HTTP header name.");
        }

        foreach (var network in options.Clients.AllowList.Concat(options.Clients.BlockList))
        {
            if (!ClientKeyResolver.TryParseNetwork(network, out _))
            {
                errors.Add($"Clients entry '{network}' is not a valid IP address or CIDR range.");
            }
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }

    private static void ValidatePolicy(string name, PolicyOptions policy, BotDefenceOptions options, List<string> errors)
    {
        if (!policy.Enabled)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(policy.Strategy) || !options.Strategies.ContainsKey(policy.Strategy))
        {
            errors.Add($"Policies:{name}:Strategy '{policy.Strategy}' must name a configured strategy.");
        }

        foreach (var preset in policy.PathPresets.Where(static p => !PathPresets.TryGet(p, out _)))
        {
            errors.Add($"Policies:{name}:PathPresets contains unknown preset '{preset}'.");
        }

        foreach (var pattern in policy.Paths.Concat(policy.AllowPaths).Where(static p => !p.StartsWith('/')))
        {
            errors.Add($"Policies:{name} path pattern '{pattern}' must start with '/'.");
        }

        if (policy.Strikes.Threshold < 1 || policy.Strikes.Window <= TimeSpan.Zero || policy.Strikes.CoolDown < TimeSpan.Zero)
        {
            errors.Add($"Policies:{name}:Strikes needs Threshold >= 1, Window > 0 and CoolDown >= 0.");
        }
    }

    private static void ValidateStrategy(string name, StrategyOptions strategy, List<string> errors)
    {
        if (strategy.StatusCode is < 100 or > 599)
        {
            errors.Add($"Strategies:{name}:StatusCode must be between 100 and 599.");
        }

        switch (strategy.Type)
        {
            case StrategyType.Tarpit:
                if (strategy.Interval <= TimeSpan.Zero || strategy.MaxDuration <= TimeSpan.Zero)
                {
                    errors.Add($"Strategies:{name}: Interval and MaxDuration must be greater than zero.");
                }

                break;
            case StrategyType.Garbage:
                if (strategy.MinBytes < 0 || strategy.MaxBytes < strategy.MinBytes || strategy.MaxBytes > MaxGarbageBytes)
                {
                    errors.Add($"Strategies:{name}: need 0 <= MinBytes <= MaxBytes <= {MaxGarbageBytes}.");
                }

                break;
            case StrategyType.Redirect:
                if (string.IsNullOrWhiteSpace(strategy.Location)
                    || !(strategy.Location.StartsWith('/') || Uri.TryCreate(strategy.Location, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"))
                {
                    errors.Add($"Strategies:{name}:Location must be an absolute http(s) URL or a path starting with '/'.");
                }

                break;
            case StrategyType.Fake:
                if (strategy.Profile == FakeProfile.None && strategy.Body is null)
                {
                    errors.Add($"Strategies:{name}: Fake needs a Body or a Profile.");
                }

                break;
        }
    }

    private static void ValidateAssignments(string kind, Dictionary<string, AssignmentOptions> assignments, BotDefenceOptions options, List<string> errors)
    {
        foreach (var (key, assignment) in assignments)
        {
            if (string.IsNullOrWhiteSpace(assignment.Policy) || !options.Policies.ContainsKey(assignment.Policy))
            {
                errors.Add($"Assignments:{kind}:{key}:Policy '{assignment.Policy}' must name a configured policy.");
            }

            if (assignment.Strategy is not null && !options.Strategies.ContainsKey(assignment.Strategy))
            {
                errors.Add($"Assignments:{kind}:{key}:Strategy '{assignment.Strategy}' must name a configured strategy.");
            }
        }
    }

    private static bool IsValidHeaderName(string name) =>
        name.All(static c => char.IsAsciiLetterOrDigit(c) || c == '-');

    private static bool IsValidHostPattern(string host)
    {
        if (string.IsNullOrWhiteSpace(host) || host.Any(char.IsWhiteSpace))
        {
            return false;
        }

        var stars = host.Count(static c => c == '*');
        return stars == 0 || (stars == 1 && host.StartsWith("*.", StringComparison.Ordinal) && host.Length > 2);
    }
}

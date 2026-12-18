using HwoodiwissReverseProxy.Features.BotDefence.Detection;
using HwoodiwissReverseProxy.Features.BotDefence.Responses;
using HwoodiwissReverseProxy.Features.BotDefence.Tracking;

namespace HwoodiwissReverseProxy.Features.BotDefence.Pipeline;

/// <summary>Shared detect, strike and respond logic used by both the YARP pipeline middleware and the unmatched-request fallback.</summary>
internal sealed class BotDefenceHandler(
    BotDefenceSnapshotProvider snapshots,
    StrikeStore strikes,
    ResponseStrategyFactory strategies,
    BotDefenceMetrics metrics,
    ILogger<BotDefenceHandler> logger)
{
    /// <summary>Returns true when the request was answered and must not be processed further.</summary>
    public async ValueTask<bool> TryHandleAsync(HttpContext context, string? routeId, string? clusterId)
    {
        var snapshot = snapshots.Current;
        if (!snapshot.Enabled)
        {
            return false;
        }

        var address = ClientKeyResolver.ResolveAddress(context, snapshot.IpHeader);
        if (ClientKeyResolver.IsInAny(snapshot.Allow, address))
        {
            return false;
        }

        var assignment = snapshot.Resolver.Resolve(routeId, clusterId, context.Request.Host.Host);
        if (!snapshot.Policies.TryGetValue(assignment.Policy, out var policy) || !policy.Enabled)
        {
            return false;
        }

        var clientKey = ClientKeyResolver.GetKey(address);
        var path = RequestNormaliser.NormalisePath(context.Request.Path.Value);

        var blocked = ClientKeyResolver.IsInAny(snapshot.Block, address);
        var detection = blocked
            ? DetectionResult.Hostile("blocklist")
            : ThreatDetector.Detect(policy, path, context.Request.Headers.UserAgent.ToString());

        if (!detection.IsHostile && policy.Strikes.CoolDown > TimeSpan.Zero && strikes.IsFlagged(clientKey))
        {
            detection = DetectionResult.Hostile("flagged-client");
        }

        if (!detection.IsHostile)
        {
            return false;
        }

        var count = blocked ? int.MaxValue : strikes.Record(clientKey, policy.Strikes, snapshot.Limits.MaxTrackedClients);
        var reason = detection.Reason!;
        metrics.Detected(policy.Name, reason, routeId, snapshot.DryRun);
        var loggedPath = Truncate(path);
        var loggedCount = count == int.MaxValue ? -1 : count;
        logger.Detected(clientKey, reason, loggedPath, policy.Name, loggedCount);

        if (count < policy.Strikes.Threshold)
        {
            return false;
        }

        var strategyName = assignment.Strategy ?? policy.StrategyName!;
        if (snapshot.DryRun)
        {
            logger.DryRun(strategyName, clientKey);
            return false;
        }

        if (!snapshot.Strategies.TryGetValue(strategyName, out var strategyOptions))
        {
            logger.UnknownStrategy(strategyName);
            context.Abort();
            return true;
        }

        logger.Acting(strategyName, clientKey);
        metrics.Acted(strategyName, routeId);
        await strategies.Get(strategyOptions.Type).ExecuteAsync(new BotResponseContext(context, strategyOptions, clientKey, snapshot.Limits));
        return true;
    }

    private static string Truncate(string value) => value.Length <= 200 ? value : value[..200];
}

using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace HwoodiwissReverseProxy.Features.BotDefence;

internal sealed class BotDefenceMetrics : IDisposable
{
    public const string MeterName = "HwoodiwissReverseProxy.BotDefence";

    private readonly Meter _meter = new(MeterName);
    private readonly Counter<long> _detections;
    private readonly Counter<long> _actions;
    private readonly UpDownCounter<int> _activeTarpits;

    public BotDefenceMetrics()
    {
        _detections = _meter.CreateCounter<long>("botdefence.detections", description: "Requests detected as hostile.");
        _actions = _meter.CreateCounter<long>("botdefence.actions", description: "Responses issued to hostile requests.");
        _activeTarpits = _meter.CreateUpDownCounter<int>("botdefence.tarpits.active", description: "Connections currently held by a tarpit.");
    }

    public void Detected(string policy, string reason, string? routeId, bool dryRun) =>
        _detections.Add(1,
            new KeyValuePair<string, object?>("policy", policy),
            new KeyValuePair<string, object?>("reason", reason),
            new KeyValuePair<string, object?>("route_id", routeId),
            new KeyValuePair<string, object?>("dry_run", dryRun));

    public void Acted(string strategy, string? routeId) =>
        _actions.Add(1,
            new KeyValuePair<string, object?>("strategy", strategy),
            new KeyValuePair<string, object?>("route_id", routeId));

    public void TarpitStarted() => _activeTarpits.Add(1);

    public void TarpitEnded() => _activeTarpits.Add(-1);

    public void Dispose() => _meter.Dispose();
}

using System.Collections.Frozen;
using System.Net;
using HwoodiwissReverseProxy.Features.BotDefence.Detection;
using HwoodiwissReverseProxy.Features.BotDefence.Tracking;
using Microsoft.Extensions.Options;

namespace HwoodiwissReverseProxy.Features.BotDefence;

/// <summary>Immutable, pre-compiled view of <see cref="BotDefenceOptions"/> used on the hot path.</summary>
internal sealed class BotDefenceSnapshot
{
    public static BotDefenceSnapshot Disabled { get; } = new();

    private BotDefenceSnapshot()
    {
        Policies = FrozenDictionary<string, DetectionPolicy>.Empty;
        Strategies = FrozenDictionary<string, StrategyOptions>.Empty;
        Resolver = new AssignmentResolver(string.Empty, new AssignmentsOptions());
        Limits = new LimitsOptions();
        Allow = [];
        Block = [];
    }

    private BotDefenceSnapshot(BotDefenceOptions options)
    {
        Enabled = true;
        DryRun = options.DryRun;
        Policies = options.Policies
            .ToFrozenDictionary(static p => p.Key, static p => DetectionPolicy.Create(p.Key, p.Value), StringComparer.OrdinalIgnoreCase);
        Strategies = options.Strategies.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
        Resolver = new AssignmentResolver(options.DefaultPolicy!, options.Assignments);
        Limits = options.Limits;
        IpHeader = string.IsNullOrWhiteSpace(options.Clients.IpHeader) ? null : options.Clients.IpHeader.Trim();
        Allow = ParseNetworks(options.Clients.AllowList);
        Block = ParseNetworks(options.Clients.BlockList);
    }

    public bool Enabled { get; }

    public bool DryRun { get; }

    public FrozenDictionary<string, DetectionPolicy> Policies { get; }

    public FrozenDictionary<string, StrategyOptions> Strategies { get; }

    public AssignmentResolver Resolver { get; }

    public LimitsOptions Limits { get; }

    public string? IpHeader { get; }

    public IPNetwork[] Allow { get; }

    public IPNetwork[] Block { get; }

    public static BotDefenceSnapshot Create(BotDefenceOptions options) => options.Enabled ? new BotDefenceSnapshot(options) : Disabled;

    private static IPNetwork[] ParseNetworks(List<string> values) =>
        [.. values.Select(static v => ClientKeyResolver.TryParseNetwork(v, out var n) ? n : throw new FormatException($"Invalid network '{v}'."))];
}

internal sealed class BotDefenceSnapshotProvider : IDisposable
{
    private readonly ILogger<BotDefenceSnapshotProvider> _logger;
    private readonly IDisposable? _subscription;
    private BotDefenceSnapshot _current;

    public BotDefenceSnapshotProvider(IOptionsMonitor<BotDefenceOptions> monitor, ILogger<BotDefenceSnapshotProvider> logger)
    {
        _logger = logger;
        _current = BotDefenceSnapshot.Create(monitor.CurrentValue);
        _subscription = monitor.OnChange(Reload);
    }

    public BotDefenceSnapshot Current => Volatile.Read(ref _current);

    public void Dispose() => _subscription?.Dispose();

    private void Reload(BotDefenceOptions options)
    {
        try
        {
            Volatile.Write(ref _current, BotDefenceSnapshot.Create(options));
        }
        catch (Exception ex)
        {
            _logger.ReloadFailed(ex);
        }
    }
}

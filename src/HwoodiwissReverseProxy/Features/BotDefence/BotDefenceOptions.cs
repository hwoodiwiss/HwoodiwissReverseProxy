namespace HwoodiwissReverseProxy.Features.BotDefence;

internal sealed class BotDefenceOptions
{
    public const string SectionName = "BotDefence";

    public bool Enabled { get; set; }

    public bool DryRun { get; set; }

    public string? DefaultPolicy { get; set; }

    public Dictionary<string, PolicyOptions> Policies { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, StrategyOptions> Strategies { get; } = new(StringComparer.OrdinalIgnoreCase);

    public AssignmentsOptions Assignments { get; } = new();

    public LimitsOptions Limits { get; } = new();

    public ClientsOptions Clients { get; } = new();
}

internal sealed class PolicyOptions
{
    public bool Enabled { get; set; } = true;

    public List<string> PathPresets { get; } = [];

    public List<string> Paths { get; } = [];

    public List<string> AllowPaths { get; } = [];

    public List<string> UserAgents { get; } = [];

    public string? Strategy { get; set; }

    public StrikeOptions Strikes { get; } = new();
}

internal sealed class StrikeOptions
{
    public int Threshold { get; set; } = 1;

    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>When greater than zero, a client reaching the threshold is treated as hostile on every request for this long.</summary>
    public TimeSpan CoolDown { get; set; } = TimeSpan.Zero;
}

internal enum StrategyType
{
    Tarpit,
    Garbage,
    Redirect,
    Fake,
    Abort,
}

internal enum FakeProfile
{
    None,
    Env,
    GitHead,
}

internal sealed class StrategyOptions
{
    public StrategyType Type { get; set; }

    public int StatusCode { get; set; } = 200;

    public string? ContentType { get; set; }

    // Tarpit
    public TimeSpan Interval { get; set; } = TimeSpan.FromSeconds(5);

    public TimeSpan MaxDuration { get; set; } = TimeSpan.FromHours(1);

    // Garbage
    public int MinBytes { get; set; } = 1024;

    public int MaxBytes { get; set; } = 65536;

    // Redirect
    public string? Location { get; set; }

    // Fake
    public string? Body { get; set; }

    public FakeProfile Profile { get; set; }
}

internal sealed class AssignmentsOptions
{
    public Dictionary<string, AssignmentOptions> Routes { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, AssignmentOptions> Clusters { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, AssignmentOptions> Hosts { get; } = new(StringComparer.OrdinalIgnoreCase);
}

internal sealed class AssignmentOptions
{
    public string? Policy { get; set; }

    public string? Strategy { get; set; }
}

internal sealed class LimitsOptions
{
    public int MaxConcurrentTarpits { get; set; } = 200;

    public int MaxTarpitsPerClient { get; set; } = 5;

    public int MaxTrackedClients { get; set; } = 50_000;
}

internal sealed class ClientsOptions
{
    /// <summary>Request header holding the real client address, e.g. CF-Connecting-IP. Only enable when every request arrives through a proxy that sets it.</summary>
    public string? IpHeader { get; set; }

    public List<string> AllowList { get; } = [];

    public List<string> BlockList { get; } = [];
}

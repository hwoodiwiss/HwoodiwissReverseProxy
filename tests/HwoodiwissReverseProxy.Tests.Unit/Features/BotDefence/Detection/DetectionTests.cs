using HwoodiwissReverseProxy.Features.BotDefence;
using HwoodiwissReverseProxy.Features.BotDefence.Detection;

namespace HwoodiwissReverseProxy.Tests.Unit.Features.BotDefence.Detection;

public class RequestNormaliserTests
{
    [Theory]
    [InlineData(null, "/")]
    [InlineData("", "/")]
    [InlineData("/.GIT/Config", "/.git/config")]
    [InlineData("//a///b", "/a/b")]
    [InlineData("/a/./b/../c", "/a/c")]
    [InlineData("/../../etc/passwd", "/etc/passwd")]
    [InlineData("/%2e%67it/config", "/.git/config")]
    [InlineData("/%252e%2567it/config", "/.git/config")]
    [InlineData("/app;jsessionid=1/.env", "/app/.env")]
    [InlineData("\\.git\\config", "/.git/config")]
    public void NormalisePath_Canonicalises(string? input, string expected) =>
        RequestNormaliser.NormalisePath(input).ShouldBe(expected);
}

public class PathMatcherTests
{
    [Theory]
    [InlineData("/**/.git/**", "/.git/config", true)]
    [InlineData("/**/.git/**", "/a/b/.git/config", true)]
    [InlineData("/**/.git/**", "/.git", true)]
    [InlineData("/**/.git/**", "/.github/workflows", false)]
    [InlineData("/**/.env*", "/.env", true)]
    [InlineData("/**/.env*", "/app/.env.local", true)]
    [InlineData("/**/*.sql", "/dump.sql", true)]
    [InlineData("/**/*.sql", "/a/b/dump.sql", true)]
    [InlineData("/**/*.sql", "/dump.sqlite", false)]
    [InlineData("/wp-login.php", "/wp-login.php", true)]
    [InlineData("/wp-login.php", "/x/wp-login.php", false)]
    [InlineData("/api/*", "/api/users", true)]
    [InlineData("/api/*", "/api/users/1", false)]
    [InlineData("/api/**", "/api/users/1", true)]
    public void IsMatch_FollowsGlobRules(string pattern, string path, bool expected) =>
        new PathMatcher([pattern]).IsMatch(path).ShouldBe(expected);

    [Fact]
    public void IsMatch_WithNoPatterns_NeverMatches() =>
        new PathMatcher([]).IsMatch("/anything").ShouldBeFalse();
}

public class ThreatDetectorTests
{
    private static DetectionPolicy Policy(Action<PolicyOptions>? configure = null)
    {
        var options = new PolicyOptions { Strategy = "s" };
        options.PathPresets.Add("SensitiveFiles");
        options.UserAgents.Add("sqlmap");
        configure?.Invoke(options);
        return DetectionPolicy.Create("p", options);
    }

    [Fact]
    public void Detect_SensitivePath_IsHostile() =>
        ThreatDetector.Detect(Policy(), "/.env", null).ShouldBe(DetectionResult.Hostile("path"));

    [Fact]
    public void Detect_ScannerUserAgent_IsHostile() =>
        ThreatDetector.Detect(Policy(), "/", "Mozilla SQLMap/1.0").ShouldBe(DetectionResult.Hostile("user-agent"));

    [Fact]
    public void Detect_OrdinaryRequest_IsClean() =>
        ThreatDetector.Detect(Policy(), "/index.html", "Mozilla/5.0").IsHostile.ShouldBeFalse();

    [Fact]
    public void Detect_AllowedPath_WinsOverBlocked() =>
        ThreatDetector.Detect(Policy(o => o.AllowPaths.Add("/.well-known/**")), "/.well-known/.env", null).IsHostile.ShouldBeFalse();

    [Fact]
    public void Detect_DisabledPolicy_IsClean() =>
        ThreatDetector.Detect(Policy(o => o.Enabled = false), "/.env", null).IsHostile.ShouldBeFalse();
}

public class AssignmentResolverTests
{
    private static AssignmentResolver Create()
    {
        var assignments = new AssignmentsOptions();
        assignments.Routes["route1"] = new AssignmentOptions { Policy = "route-policy", Strategy = "route-strategy" };
        assignments.Clusters["cluster1"] = new AssignmentOptions { Policy = "cluster-policy" };
        assignments.Hosts["blog.example.com"] = new AssignmentOptions { Policy = "exact-host" };
        assignments.Hosts["*.example.com"] = new AssignmentOptions { Policy = "wildcard-host" };
        assignments.Hosts["*.deep.example.com"] = new AssignmentOptions { Policy = "deep-wildcard-host" };
        return new AssignmentResolver("default", assignments);
    }

    [Fact]
    public void Resolve_RouteBeatsClusterAndHost() =>
        Create().Resolve("route1", "cluster1", "blog.example.com").ShouldBe(new ResolvedAssignment("route-policy", "route-strategy"));

    [Fact]
    public void Resolve_ClusterBeatsHost() =>
        Create().Resolve("other", "cluster1", "blog.example.com").Policy.ShouldBe("cluster-policy");

    [Fact]
    public void Resolve_ExactHostBeatsWildcard() =>
        Create().Resolve(null, null, "BLOG.example.com").Policy.ShouldBe("exact-host");

    [Fact]
    public void Resolve_WildcardMatchesSubdomains() =>
        Create().Resolve(null, null, "shop.example.com").Policy.ShouldBe("wildcard-host");

    [Fact]
    public void Resolve_LongestWildcardWins() =>
        Create().Resolve(null, null, "a.deep.example.com").Policy.ShouldBe("deep-wildcard-host");

    [Fact]
    public void Resolve_WildcardDoesNotMatchApex() =>
        Create().Resolve(null, null, "example.com").Policy.ShouldBe("default");

    [Fact]
    public void Resolve_UnknownEverything_UsesDefault() =>
        Create().Resolve("x", "y", "other.org").ShouldBe(new ResolvedAssignment("default", null));

    [Fact]
    public void Resolve_TrailingDotHost_IsNormalised() =>
        Create().Resolve(null, null, "blog.example.com.").Policy.ShouldBe("exact-host");
}

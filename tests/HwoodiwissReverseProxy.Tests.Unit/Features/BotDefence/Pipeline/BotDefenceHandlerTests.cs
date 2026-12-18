using HwoodiwissReverseProxy.Features.BotDefence;
using HwoodiwissReverseProxy.Features.BotDefence.Pipeline;
using Microsoft.Extensions.DependencyInjection;

namespace HwoodiwissReverseProxy.Tests.Unit.Features.BotDefence.Pipeline;

public class BotDefenceHandlerTests
{
    private static BotDefenceHandler CreateHandler(Action<BotDefenceOptions>? tweak = null, StrategyType strategy = StrategyType.Garbage, int threshold = 1)
    {
        var options = BotDefenceTestSupport.BasicOptions(strategy, threshold);
        tweak?.Invoke(options);
        var provider = BotDefenceTestSupport.BuildServices(o => BotDefenceTestSupport.Copy(options, o));
        return provider.GetRequiredService<BotDefenceHandler>();
    }

    [Fact]
    public async Task Disabled_NeverHandles()
    {
        var handler = CreateHandler(o => o.Enabled = false);

        (await handler.TryHandleAsync(BotDefenceTestSupport.NewContext("/.env"), null, null)).ShouldBeFalse();
    }

    [Fact]
    public async Task CleanRequest_PassesThrough()
    {
        var handler = CreateHandler();

        (await handler.TryHandleAsync(BotDefenceTestSupport.NewContext("/index.html"), null, null)).ShouldBeFalse();
    }

    [Fact]
    public async Task HostilePath_IsAnswered()
    {
        var handler = CreateHandler();
        var http = BotDefenceTestSupport.NewContext("/.git/config");

        (await handler.TryHandleAsync(http, null, null)).ShouldBeTrue();
        ((MemoryStream)http.Response.Body).Length.ShouldBe(10);
    }

    [Fact]
    public async Task EncodedHostilePath_IsStillDetected()
    {
        var handler = CreateHandler();

        (await handler.TryHandleAsync(BotDefenceTestSupport.NewContext("/%252e%2567it/config"), null, null)).ShouldBeTrue();
    }

    [Fact]
    public async Task RouteAssignedToOffPolicy_PassesThrough()
    {
        var handler = CreateHandler(o => o.Assignments.Routes["wordpress"] = new AssignmentOptions { Policy = "Off" });

        (await handler.TryHandleAsync(BotDefenceTestSupport.NewContext("/.env"), "wordpress", null)).ShouldBeFalse();
        (await handler.TryHandleAsync(BotDefenceTestSupport.NewContext("/.env"), "other", null)).ShouldBeTrue();
    }

    [Fact]
    public async Task HostAssignedToOffPolicy_AppliesWithoutARoute()
    {
        var handler = CreateHandler(o => o.Assignments.Hosts["*.internal.test"] = new AssignmentOptions { Policy = "Off" });

        (await handler.TryHandleAsync(BotDefenceTestSupport.NewContext("/.env", host: "app.internal.test"), null, null)).ShouldBeFalse();
        (await handler.TryHandleAsync(BotDefenceTestSupport.NewContext("/.env", host: "public.test"), null, null)).ShouldBeTrue();
    }

    [Fact]
    public async Task DryRun_DetectsButNeverResponds()
    {
        var handler = CreateHandler(o => o.DryRun = true);
        var http = BotDefenceTestSupport.NewContext("/.env");

        (await handler.TryHandleAsync(http, null, null)).ShouldBeFalse();
        ((MemoryStream)http.Response.Body).Length.ShouldBe(0);
    }

    [Fact]
    public async Task Threshold_OnlyActsOnceReached()
    {
        var handler = CreateHandler(threshold: 2);

        (await handler.TryHandleAsync(BotDefenceTestSupport.NewContext("/.env"), null, null)).ShouldBeFalse();
        (await handler.TryHandleAsync(BotDefenceTestSupport.NewContext("/.env"), null, null)).ShouldBeTrue();
        (await handler.TryHandleAsync(BotDefenceTestSupport.NewContext("/.env", ip: "198.51.100.9"), null, null)).ShouldBeFalse();
    }

    [Fact]
    public async Task AllowListedClient_IsNeverHandled()
    {
        var handler = CreateHandler(o => o.Clients.AllowList.Add("10.0.0.0/8"));

        (await handler.TryHandleAsync(BotDefenceTestSupport.NewContext("/.env", ip: "10.1.1.1"), null, null)).ShouldBeFalse();
    }

    [Fact]
    public async Task BlockListedClient_IsHandledOnAnyPath()
    {
        var handler = CreateHandler(o => o.Clients.BlockList.Add("203.0.113.0/24"));

        (await handler.TryHandleAsync(BotDefenceTestSupport.NewContext("/index.html"), null, null)).ShouldBeTrue();
    }

    [Fact]
    public async Task IpHeader_IsUsedForBlockList()
    {
        var handler = CreateHandler(o =>
        {
            o.Clients.IpHeader = "CF-Connecting-IP";
            o.Clients.BlockList.Add("198.51.100.0/24");
        });
        var http = BotDefenceTestSupport.NewContext("/index.html", ip: "10.244.0.1");
        http.Request.Headers["CF-Connecting-IP"] = "198.51.100.7";

        (await handler.TryHandleAsync(http, null, null)).ShouldBeTrue();
    }

    [Theory]
    [InlineData("not-an-ip")]
    [InlineData("198.51.100.7, 198.51.100.8")]
    public async Task IpHeader_InvalidValueFallsBackToPeerAddress(string value)
    {
        var handler = CreateHandler(o =>
        {
            o.Clients.IpHeader = "CF-Connecting-IP";
            o.Clients.BlockList.Add("198.51.100.0/24");
        });
        var http = BotDefenceTestSupport.NewContext("/index.html", ip: "10.244.0.1");
        http.Request.Headers["CF-Connecting-IP"] = value;

        (await handler.TryHandleAsync(http, null, null)).ShouldBeFalse();
    }

    [Fact]
    public async Task IpHeader_IgnoredWhenNotConfigured()
    {
        var handler = CreateHandler(o => o.Clients.BlockList.Add("198.51.100.0/24"));
        var http = BotDefenceTestSupport.NewContext("/index.html", ip: "10.244.0.1");
        http.Request.Headers["CF-Connecting-IP"] = "198.51.100.7";

        (await handler.TryHandleAsync(http, null, null)).ShouldBeFalse();
    }

    [Fact]
    public async Task CoolDown_TreatsFlaggedClientAsHostileEverywhere()
    {
        var handler = CreateHandler(o => o.Policies["Standard"].Strikes.CoolDown = TimeSpan.FromMinutes(5));

        (await handler.TryHandleAsync(BotDefenceTestSupport.NewContext("/index.html"), null, null)).ShouldBeFalse();
        (await handler.TryHandleAsync(BotDefenceTestSupport.NewContext("/.env"), null, null)).ShouldBeTrue();
        (await handler.TryHandleAsync(BotDefenceTestSupport.NewContext("/index.html"), null, null)).ShouldBeTrue();
    }

    [Fact]
    public async Task StrategyOverride_OnAssignmentIsUsed()
    {
        var handler = CreateHandler(o =>
        {
            o.Strategies["Redirecting"] = new StrategyOptions { Type = StrategyType.Redirect, Location = "/away" };
            o.Assignments.Routes["api"] = new AssignmentOptions { Policy = "Standard", Strategy = "Redirecting" };
        });
        var http = BotDefenceTestSupport.NewContext("/.env");

        (await handler.TryHandleAsync(http, "api", null)).ShouldBeTrue();
        http.Response.StatusCode.ShouldBe(302);
    }
}

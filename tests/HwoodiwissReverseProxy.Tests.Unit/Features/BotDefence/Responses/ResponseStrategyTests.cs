using HwoodiwissReverseProxy.Features.BotDefence;
using HwoodiwissReverseProxy.Features.BotDefence.Responses;
using HwoodiwissReverseProxy.Features.BotDefence.Tracking;
using Microsoft.Extensions.Logging.Abstractions;

namespace HwoodiwissReverseProxy.Tests.Unit.Features.BotDefence.Responses;

public class ResponseStrategyTests
{
    private static BotResponseContext Context(StrategyOptions options, Microsoft.AspNetCore.Http.HttpContext? http = null, LimitsOptions? limits = null) =>
        new(http ?? BotDefenceTestSupport.NewContext("/.env"), options, "client", limits ?? new LimitsOptions());

    private static byte[] Body(Microsoft.AspNetCore.Http.HttpContext http) => ((MemoryStream)http.Response.Body).ToArray();

    [Fact]
    public async Task Garbage_WritesRequestedNumberOfBytes()
    {
        var http = BotDefenceTestSupport.NewContext("/.env");

        await new GarbageStrategy().ExecuteAsync(Context(new StrategyOptions { MinBytes = 20_000, MaxBytes = 20_000 }, http));

        Body(http).Length.ShouldBe(20_000);
        http.Response.ContentLength.ShouldBe(20_000);
    }

    [Fact]
    public async Task Redirect_SetsLocationAndStatus()
    {
        var http = BotDefenceTestSupport.NewContext("/.env");

        await new RedirectStrategy().ExecuteAsync(Context(new StrategyOptions { StatusCode = 301, Location = "https://example.org/" }, http));

        http.Response.StatusCode.ShouldBe(301);
        http.Response.Headers.Location.ToString().ShouldBe("https://example.org/");
    }

    [Fact]
    public async Task Redirect_NonRedirectStatus_FallsBackTo302()
    {
        var http = BotDefenceTestSupport.NewContext("/.env");

        await new RedirectStrategy().ExecuteAsync(Context(new StrategyOptions { StatusCode = 200, Location = "/x" }, http));

        http.Response.StatusCode.ShouldBe(302);
    }

    [Fact]
    public async Task Fake_EnvProfile_ReturnsCanaryValues()
    {
        var http = BotDefenceTestSupport.NewContext("/.env");

        await new FakeContentStrategy().ExecuteAsync(Context(new StrategyOptions { Profile = FakeProfile.Env }, http));

        System.Text.Encoding.UTF8.GetString(Body(http)).ShouldContain("canary-");
    }

    [Fact]
    public async Task Fake_Body_IsReturnedVerbatim()
    {
        var http = BotDefenceTestSupport.NewContext("/x");

        await new FakeContentStrategy().ExecuteAsync(Context(new StrategyOptions { Body = "hello", StatusCode = 418 }, http));

        System.Text.Encoding.UTF8.GetString(Body(http)).ShouldBe("hello");
        http.Response.StatusCode.ShouldBe(418);
    }

    [Fact]
    public async Task Tarpit_DripsBytesUntilClientDisconnects()
    {
        using var metrics = new BotDefenceMetrics();
        var limiter = new TarpitLimiter();
        var strategy = new TarpitStrategy(limiter, metrics, TimeProvider.System, NullLogger<TarpitStrategy>.Instance);
        using var cts = new CancellationTokenSource();
        var http = BotDefenceTestSupport.NewContext("/.git/config");
        http.RequestAborted = cts.Token;
        var options = new StrategyOptions { Interval = TimeSpan.FromMilliseconds(20), MaxDuration = TimeSpan.FromMinutes(1) };

        var running = strategy.ExecuteAsync(Context(options, http));
        await Task.Delay(300);
        limiter.Active.ShouldBe(1);
        await cts.CancelAsync();
        await running;

        Body(http).Length.ShouldBeGreaterThan(2);
        limiter.Active.ShouldBe(0);
    }

    [Fact]
    public async Task Tarpit_EndsAfterMaxDuration()
    {
        using var metrics = new BotDefenceMetrics();
        var limiter = new TarpitLimiter();
        var strategy = new TarpitStrategy(limiter, metrics, TimeProvider.System, NullLogger<TarpitStrategy>.Instance);
        var options = new StrategyOptions { Interval = TimeSpan.FromMilliseconds(20), MaxDuration = TimeSpan.FromMilliseconds(150) };

        await strategy.ExecuteAsync(Context(options)).WaitAsync(TimeSpan.FromSeconds(10));

        limiter.Active.ShouldBe(0);
    }

    [Fact]
    public async Task Tarpit_AtCapacity_DoesNotHoldConnection()
    {
        using var metrics = new BotDefenceMetrics();
        var limiter = new TarpitLimiter();
        var limits = new LimitsOptions { MaxConcurrentTarpits = 1, MaxTarpitsPerClient = 1 };
        limiter.TryAcquire("client", limits, out _);
        var strategy = new TarpitStrategy(limiter, metrics, TimeProvider.System, NullLogger<TarpitStrategy>.Instance);
        var options = new StrategyOptions { Interval = TimeSpan.FromMilliseconds(20), MaxDuration = TimeSpan.FromMinutes(1) };

        await strategy.ExecuteAsync(Context(options, limits: limits)).WaitAsync(TimeSpan.FromSeconds(5));

        limiter.Active.ShouldBe(1);
    }
}

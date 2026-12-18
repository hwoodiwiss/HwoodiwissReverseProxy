using System.Net;
using HwoodiwissReverseProxy.Features.BotDefence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Yarp.ReverseProxy.Configuration;

namespace HwoodiwissReverseProxy.Tests.Integration;

/// <summary>
/// Wires the bot defence slice exactly as Program.cs does, but in a single in-memory host so the
/// tests don't depend on the two-host entry point.
/// </summary>
public sealed class BotDefenceTests : IAsyncLifetime
{
    private WebApplication? _app;
    private HttpClient? _client;

    private HttpClient Client => _client ?? throw new InvalidOperationException("Host not started.");

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["BotDefence:Enabled"] = "true",
            ["BotDefence:DefaultPolicy"] = "Standard",
            ["BotDefence:Policies:Standard:Strategy"] = "Garbage",
            ["BotDefence:Policies:Standard:PathPresets:0"] = "SensitiveFiles",
            ["BotDefence:Policies:Off:Enabled"] = "false",
            ["BotDefence:Strategies:Garbage:Type"] = "Garbage",
            ["BotDefence:Strategies:Garbage:MinBytes"] = "16",
            ["BotDefence:Strategies:Garbage:MaxBytes"] = "16",
            ["BotDefence:Strategies:Slow:Type"] = "Tarpit",
            ["BotDefence:Strategies:Slow:Interval"] = "00:00:00.050",
            ["BotDefence:Assignments:Hosts:tarpit.test:Policy"] = "Standard",
            ["BotDefence:Assignments:Hosts:tarpit.test:Strategy"] = "Slow",
            ["BotDefence:Assignments:Routes:routed-off:Policy"] = "Off",
        });

        RouteConfig[] routes =
        [
            new() { RouteId = "routed-on", ClusterId = "dead", Match = new RouteMatch { Hosts = ["on.test"], Path = "/{**rest}" } },
            new() { RouteId = "routed-off", ClusterId = "dead", Match = new RouteMatch { Hosts = ["off.test"], Path = "/{**rest}" } },
        ];
        ClusterConfig[] clusters =
        [
            new()
            {
                ClusterId = "dead",
                Destinations = new Dictionary<string, DestinationConfig> { ["d"] = new() { Address = "http://127.0.0.1:1/" } },
            },
        ];

        builder.Services.AddReverseProxy().LoadFromMemory(routes, clusters).AddBotDefence();

        _app = builder.Build();
        _app.MapReverseProxy(pipeline =>
        {
            pipeline.UseBotDefence();
            pipeline.UseSessionAffinity();
            pipeline.UseLoadBalancing();
            pipeline.UsePassiveHealthChecks();
        });
        _app.MapBotDefenceFallback();

        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }

    private static HttpRequestMessage Get(string host, string path) => new(HttpMethod.Get, $"http://{host}{path}");

    [Fact]
    public async Task UnmatchedHostilePath_GetsGarbage()
    {
        var response = await Client.SendAsync(Get("nowhere.test", "/.git/config"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsByteArrayAsync()).Length.ShouldBe(16);
    }

    [Fact]
    public async Task UnmatchedCleanPath_Gets404()
    {
        var response = await Client.SendAsync(Get("nowhere.test", "/index.html"));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task MatchedRoute_HostilePath_IsDefended()
    {
        var response = await Client.SendAsync(Get("on.test", "/.env"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsByteArrayAsync()).Length.ShouldBe(16);
    }

    [Fact]
    public async Task MatchedRoute_CleanPath_IsProxied()
    {
        var response = await Client.SendAsync(Get("on.test", "/index.html"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task RouteAssignedToOffPolicy_IsNotDefended()
    {
        var response = await Client.SendAsync(Get("off.test", "/.env"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task HostAssignedToTarpit_DripsBytes()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        using var response = await Client.SendAsync(Get("tarpit.test", "/.env"), HttpCompletionOption.ResponseHeadersRead, cts.Token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        await using var stream = await response.Content.ReadAsStreamAsync(cts.Token);
        var buffer = new byte[3];
        var read = 0;
        while (read < buffer.Length)
        {
            var n = await stream.ReadAsync(buffer.AsMemory(read), cts.Token);
            n.ShouldBeGreaterThan(0);
            read += n;
        }
    }
}

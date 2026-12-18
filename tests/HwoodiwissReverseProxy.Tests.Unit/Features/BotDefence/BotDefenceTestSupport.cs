using System.Net;
using HwoodiwissReverseProxy.Features.BotDefence;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Yarp.ReverseProxy.Configuration;

namespace HwoodiwissReverseProxy.Tests.Unit.Features.BotDefence;

internal static class BotDefenceTestSupport
{
    public static ServiceProvider BuildServices(Action<BotDefenceOptions> configure)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddReverseProxy().AddBotDefence();
        services.Configure(configure);
        return services.BuildServiceProvider();
    }

    public static BotDefenceOptions BasicOptions(StrategyType strategy = StrategyType.Garbage, int threshold = 1)
    {
        var options = new BotDefenceOptions { Enabled = true, DefaultPolicy = "Standard" };
        options.Policies["Standard"] = NewPolicy(threshold);
        options.Policies["Off"] = new PolicyOptions { Enabled = false };
        options.Strategies["Default"] = new StrategyOptions
        {
            Type = strategy,
            MinBytes = 10,
            MaxBytes = 10,
            Location = "/elsewhere",
            Interval = TimeSpan.FromMilliseconds(20),
            MaxDuration = TimeSpan.FromSeconds(30),
        };
        return options;
    }

    public static PolicyOptions NewPolicy(int threshold = 1)
    {
        var policy = new PolicyOptions { Strategy = "Default" };
        policy.PathPresets.Add("SensitiveFiles");
        policy.Strikes.Threshold = threshold;
        return policy;
    }

    public static void Copy(BotDefenceOptions from, BotDefenceOptions to)
    {
        to.Enabled = from.Enabled;
        to.DryRun = from.DryRun;
        to.DefaultPolicy = from.DefaultPolicy;
        foreach (var (key, value) in from.Policies)
        {
            to.Policies[key] = value;
        }

        foreach (var (key, value) in from.Strategies)
        {
            to.Strategies[key] = value;
        }

        foreach (var (key, value) in from.Assignments.Routes)
        {
            to.Assignments.Routes[key] = value;
        }

        foreach (var (key, value) in from.Assignments.Hosts)
        {
            to.Assignments.Hosts[key] = value;
        }

        to.Clients.IpHeader = from.Clients.IpHeader;
        to.Clients.AllowList.AddRange(from.Clients.AllowList);
        to.Clients.BlockList.AddRange(from.Clients.BlockList);
    }

    public static DefaultHttpContext NewContext(string path, string ip = "203.0.113.5", string host = "example.com", string? userAgent = null)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        context.Request.Host = new HostString(host);
        context.Connection.RemoteIpAddress = IPAddress.Parse(ip);
        context.Response.Body = new MemoryStream();
        if (userAgent is not null)
        {
            context.Request.Headers.UserAgent = userAgent;
        }

        return context;
    }
}

internal sealed class MutableTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public void Advance(TimeSpan by) => _now += by;

    public override DateTimeOffset GetUtcNow() => _now;
}

using System.Net;
using HwoodiwissReverseProxy.Features.BotDefence;
using HwoodiwissReverseProxy.Features.BotDefence.Detection;
using HwoodiwissReverseProxy.Features.BotDefence.Tracking;

namespace HwoodiwissReverseProxy.Tests.Unit.Features.BotDefence.Tracking;

public class StrikeStoreTests
{
    private static readonly StrikeSettings Settings = new(Threshold: 3, Window: TimeSpan.FromMinutes(1), CoolDown: TimeSpan.Zero);

    [Fact]
    public void Record_CountsWithinWindow()
    {
        var store = new StrikeStore(new MutableTimeProvider(DateTimeOffset.UnixEpoch));

        store.Record("a", Settings, 100).ShouldBe(1);
        store.Record("a", Settings, 100).ShouldBe(2);
        store.Record("b", Settings, 100).ShouldBe(1);
    }

    [Fact]
    public void Record_ResetsAfterWindow()
    {
        var time = new MutableTimeProvider(DateTimeOffset.UnixEpoch);
        var store = new StrikeStore(time);
        store.Record("a", Settings, 100);
        store.Record("a", Settings, 100);

        time.Advance(TimeSpan.FromMinutes(2));

        store.Record("a", Settings, 100).ShouldBe(1);
    }

    [Fact]
    public void Record_WhenFull_FailsClosedForNewClients()
    {
        var store = new StrikeStore(new MutableTimeProvider(DateTimeOffset.UnixEpoch));
        store.Record("a", Settings, 1);

        store.Record("b", Settings, 1).ShouldBe(int.MaxValue);
        store.Count.ShouldBe(1);
    }

    [Fact]
    public void Record_WhenFull_EvictsExpiredEntries()
    {
        var time = new MutableTimeProvider(DateTimeOffset.UnixEpoch);
        var store = new StrikeStore(time);
        store.Record("a", Settings, 1);

        time.Advance(TimeSpan.FromMinutes(5));

        store.Record("b", Settings, 1).ShouldBe(1);
        store.Count.ShouldBe(1);
    }

    [Fact]
    public void IsFlagged_OnlyWithCoolDownAfterThreshold()
    {
        var time = new MutableTimeProvider(DateTimeOffset.UnixEpoch);
        var store = new StrikeStore(time);
        var settings = Settings with { Threshold = 1, CoolDown = TimeSpan.FromMinutes(10) };

        store.IsFlagged("a").ShouldBeFalse();
        store.Record("a", settings, 100);
        store.IsFlagged("a").ShouldBeTrue();

        time.Advance(TimeSpan.FromMinutes(11));
        store.IsFlagged("a").ShouldBeFalse();
    }

    [Fact]
    public void IsFlagged_NeverWithoutCoolDown()
    {
        var store = new StrikeStore(new MutableTimeProvider(DateTimeOffset.UnixEpoch));
        store.Record("a", Settings with { Threshold = 1 }, 100);

        store.IsFlagged("a").ShouldBeFalse();
    }
}

public class TarpitLimiterTests
{
    private static readonly LimitsOptions Limits = new() { MaxConcurrentTarpits = 3, MaxTarpitsPerClient = 2 };

    [Fact]
    public void TryAcquire_EnforcesPerClientCap()
    {
        var limiter = new TarpitLimiter();

        limiter.TryAcquire("a", Limits, out _).ShouldBeTrue();
        limiter.TryAcquire("a", Limits, out _).ShouldBeTrue();
        limiter.TryAcquire("a", Limits, out _).ShouldBeFalse();
        limiter.TryAcquire("b", Limits, out _).ShouldBeTrue();
    }

    [Fact]
    public void TryAcquire_EnforcesGlobalCap()
    {
        var limiter = new TarpitLimiter();
        limiter.TryAcquire("a", Limits, out _);
        limiter.TryAcquire("b", Limits, out _);
        limiter.TryAcquire("c", Limits, out _);

        limiter.TryAcquire("d", Limits, out _).ShouldBeFalse();
    }

    [Fact]
    public void Dispose_ReleasesSlot()
    {
        var limiter = new TarpitLimiter();
        limiter.TryAcquire("a", Limits, out var first);
        limiter.TryAcquire("a", Limits, out _);

        limiter.TryAcquire("a", Limits, out _).ShouldBeFalse();
        first.Dispose();

        limiter.TryAcquire("a", Limits, out _).ShouldBeTrue();
        limiter.Active.ShouldBe(2);
    }
}

public class ClientKeyResolverTests
{
    [Fact]
    public void GetKey_NullAddress_IsUnknown() =>
        ClientKeyResolver.GetKey(null).ShouldBe(ClientKeyResolver.Unknown);

    [Fact]
    public void GetKey_MappedIPv4_CollapsesToIPv4() =>
        ClientKeyResolver.GetKey(IPAddress.Parse("::ffff:203.0.113.5")).ShouldBe("203.0.113.5");

    [Fact]
    public void GetKey_IPv6_CollapsesToSlash64() =>
        ClientKeyResolver.GetKey(IPAddress.Parse("2001:db8:1:2:aaaa:bbbb:cccc:dddd")).ShouldBe(ClientKeyResolver.GetKey(IPAddress.Parse("2001:db8:1:2::1")));

    [Fact]
    public void IsInAny_MatchesCidrAndSingleAddress()
    {
        ClientKeyResolver.TryParseNetwork("10.0.0.0/8", out var cidr).ShouldBeTrue();
        ClientKeyResolver.TryParseNetwork("192.0.2.1", out var single).ShouldBeTrue();
        IPNetwork[] networks = [cidr, single];

        ClientKeyResolver.IsInAny(networks, IPAddress.Parse("10.1.2.3")).ShouldBeTrue();
        ClientKeyResolver.IsInAny(networks, IPAddress.Parse("192.0.2.1")).ShouldBeTrue();
        ClientKeyResolver.IsInAny(networks, IPAddress.Parse("192.0.2.2")).ShouldBeFalse();
    }

    [Fact]
    public void TryParseNetwork_Garbage_Fails() =>
        ClientKeyResolver.TryParseNetwork("not-an-ip", out _).ShouldBeFalse();
}

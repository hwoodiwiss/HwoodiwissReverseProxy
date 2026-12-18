using HwoodiwissReverseProxy.Features.BotDefence;

namespace HwoodiwissReverseProxy.Tests.Unit.Features.BotDefence;

public class BotDefenceOptionsValidatorTests
{
    private readonly BotDefenceOptionsValidator _validator = new();

    private static BotDefenceOptions Valid() => BotDefenceTestSupport.BasicOptions();

    [Fact]
    public void Validate_Disabled_SkipsEverything() =>
        _validator.Validate(null, new BotDefenceOptions { Enabled = false, DefaultPolicy = "nope" }).Succeeded.ShouldBeTrue();

    [Fact]
    public void Validate_ValidOptions_Succeeds() =>
        _validator.Validate(null, Valid()).Succeeded.ShouldBeTrue();

    [Fact]
    public void Validate_UnknownDefaultPolicy_Fails()
    {
        var options = Valid();
        options.DefaultPolicy = "Missing";

        _validator.Validate(null, options).Failed.ShouldBeTrue();
    }

    [Fact]
    public void Validate_DisabledDefaultPolicy_Fails()
    {
        var options = Valid();
        options.DefaultPolicy = "Off";

        _validator.Validate(null, options).Failed.ShouldBeTrue();
    }

    [Fact]
    public void Validate_PolicyWithUnknownStrategy_Fails()
    {
        var options = Valid();
        options.Policies["Standard"].Strategy = "Missing";

        _validator.Validate(null, options).Failed.ShouldBeTrue();
    }

    [Fact]
    public void Validate_UnknownPreset_Fails()
    {
        var options = Valid();
        options.Policies["Standard"].PathPresets.Add("Nonsense");

        _validator.Validate(null, options).Failed.ShouldBeTrue();
    }

    [Fact]
    public void Validate_AssignmentToUnknownPolicy_Fails()
    {
        var options = Valid();
        options.Assignments.Routes["r"] = new AssignmentOptions { Policy = "Missing" };

        _validator.Validate(null, options).Failed.ShouldBeTrue();
    }

    [Theory]
    [InlineData("*")]
    [InlineData("a.*.com")]
    [InlineData("bad host")]
    public void Validate_BadHostPattern_Fails(string host)
    {
        var options = Valid();
        options.Assignments.Hosts[host] = new AssignmentOptions { Policy = "Off" };

        _validator.Validate(null, options).Failed.ShouldBeTrue();
    }

    [Fact]
    public void Validate_RedirectWithoutLocation_Fails()
    {
        var options = Valid();
        options.Strategies["Default"] = new StrategyOptions { Type = StrategyType.Redirect };

        _validator.Validate(null, options).Failed.ShouldBeTrue();
    }

    [Fact]
    public void Validate_TarpitWithZeroInterval_Fails()
    {
        var options = Valid();
        options.Strategies["Default"] = new StrategyOptions { Type = StrategyType.Tarpit, Interval = TimeSpan.Zero };

        _validator.Validate(null, options).Failed.ShouldBeTrue();
    }

    [Fact]
    public void Validate_BadClientNetwork_Fails()
    {
        var options = Valid();
        options.Clients.AllowList.Add("garbage");

        _validator.Validate(null, options).Failed.ShouldBeTrue();
    }

    [Theory]
    [InlineData("CF-Connecting-IP", false)]
    [InlineData("bad header", true)]
    [InlineData("X:Forwarded", true)]
    public void Validate_IpHeader(string header, bool fails)
    {
        var options = Valid();
        options.Clients.IpHeader = header;

        _validator.Validate(null, options).Failed.ShouldBe(fails);
    }
}

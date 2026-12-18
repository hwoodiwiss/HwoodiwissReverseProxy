namespace HwoodiwissReverseProxy.Features.BotDefence.Responses;

internal readonly record struct BotResponseContext(HttpContext HttpContext, StrategyOptions Options, string ClientKey, LimitsOptions Limits);

internal interface IBotResponseStrategy
{
    StrategyType Type { get; }

    Task ExecuteAsync(BotResponseContext context);
}

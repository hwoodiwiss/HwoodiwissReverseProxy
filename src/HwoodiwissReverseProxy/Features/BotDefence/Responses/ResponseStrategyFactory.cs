using System.Collections.Frozen;

namespace HwoodiwissReverseProxy.Features.BotDefence.Responses;

internal sealed class ResponseStrategyFactory(IEnumerable<IBotResponseStrategy> strategies)
{
    private readonly FrozenDictionary<StrategyType, IBotResponseStrategy> _strategies = strategies.ToFrozenDictionary(static s => s.Type);

    public IBotResponseStrategy Get(StrategyType type) => _strategies[type];
}

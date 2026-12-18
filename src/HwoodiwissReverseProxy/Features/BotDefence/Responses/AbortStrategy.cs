namespace HwoodiwissReverseProxy.Features.BotDefence.Responses;

internal sealed class AbortStrategy : IBotResponseStrategy
{
    public StrategyType Type => StrategyType.Abort;

    public Task ExecuteAsync(BotResponseContext context)
    {
        context.HttpContext.Abort();
        return Task.CompletedTask;
    }
}

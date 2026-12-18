namespace HwoodiwissReverseProxy.Features.BotDefence.Responses;

internal sealed class RedirectStrategy : IBotResponseStrategy
{
    public StrategyType Type => StrategyType.Redirect;

    public Task ExecuteAsync(BotResponseContext context)
    {
        var response = context.HttpContext.Response;
        response.StatusCode = context.Options.StatusCode is 301 or 302 or 303 or 307 or 308 ? context.Options.StatusCode : StatusCodes.Status302Found;
        response.Headers.Location = context.Options.Location;
        response.Headers.CacheControl = "no-store";
        response.ContentLength = 0;
        return Task.CompletedTask;
    }
}

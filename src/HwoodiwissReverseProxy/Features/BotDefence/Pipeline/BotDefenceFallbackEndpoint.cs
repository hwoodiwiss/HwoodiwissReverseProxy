namespace HwoodiwissReverseProxy.Features.BotDefence.Pipeline;

internal static class BotDefenceFallbackEndpoint
{
    public static async Task HandleAsync(HttpContext context)
    {
        var handler = context.RequestServices.GetRequiredService<BotDefenceHandler>();
        if (await handler.TryHandleAsync(context, routeId: null, clusterId: null))
        {
            return;
        }

        context.Response.StatusCode = StatusCodes.Status404NotFound;
    }
}

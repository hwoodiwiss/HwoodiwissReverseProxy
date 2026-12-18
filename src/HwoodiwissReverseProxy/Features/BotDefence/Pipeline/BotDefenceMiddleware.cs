using Yarp.ReverseProxy.Model;

namespace HwoodiwissReverseProxy.Features.BotDefence.Pipeline;

internal sealed class BotDefenceMiddleware(RequestDelegate next, BotDefenceHandler handler)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var route = context.GetReverseProxyFeature().Route.Config;
        if (await handler.TryHandleAsync(context, route.RouteId, route.ClusterId))
        {
            return;
        }

        await next(context);
    }
}

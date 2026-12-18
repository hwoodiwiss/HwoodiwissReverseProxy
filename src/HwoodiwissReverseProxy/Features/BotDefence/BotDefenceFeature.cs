using HwoodiwissReverseProxy.Features.BotDefence.Pipeline;
using HwoodiwissReverseProxy.Features.BotDefence.Responses;
using HwoodiwissReverseProxy.Features.BotDefence.Tracking;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Yarp.ReverseProxy.Configuration;

namespace HwoodiwissReverseProxy.Features.BotDefence;

public static class BotDefenceFeature
{
    public const string MeterName = BotDefenceMetrics.MeterName;

    public static IReverseProxyBuilder AddBotDefence(this IReverseProxyBuilder builder)
    {
        var services = builder.Services;

        services.AddOptions<BotDefenceOptions>().BindConfiguration(BotDefenceOptions.SectionName).ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<BotDefenceOptions>, BotDefenceOptionsValidator>());

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<BotDefenceMetrics>();
        services.TryAddSingleton<BotDefenceSnapshotProvider>();
        services.TryAddSingleton<StrikeStore>();
        services.TryAddSingleton<TarpitLimiter>();
        services.TryAddSingleton<ResponseStrategyFactory>();
        services.TryAddSingleton<BotDefenceHandler>();

        services.TryAddEnumerable(ServiceDescriptor.Singleton<IBotResponseStrategy, TarpitStrategy>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IBotResponseStrategy, GarbageStrategy>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IBotResponseStrategy, RedirectStrategy>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IBotResponseStrategy, FakeContentStrategy>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IBotResponseStrategy, AbortStrategy>());

        return builder;
    }

    /// <summary>Route-aware defence for requests that matched a YARP route. Add first in the proxy pipeline.</summary>
    public static IReverseProxyApplicationBuilder UseBotDefence(this IReverseProxyApplicationBuilder pipeline)
    {
        var handler = pipeline.ApplicationServices.GetRequiredService<BotDefenceHandler>();
        pipeline.Use(next => new BotDefenceMiddleware(next, handler).InvokeAsync);
        return pipeline;
    }

    /// <summary>Defence for requests that matched no route, which is where most scanner traffic lands.</summary>
    public static IEndpointConventionBuilder MapBotDefenceFallback(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapFallback("{**path}", BotDefenceFallbackEndpoint.HandleAsync);
}

using System.Security.Cryptography;
using HwoodiwissReverseProxy.Features.BotDefence.Tracking;
using Microsoft.AspNetCore.Server.Kestrel.Core.Features;

namespace HwoodiwissReverseProxy.Features.BotDefence.Responses;

internal sealed class TarpitStrategy(
    TarpitLimiter limiter,
    BotDefenceMetrics metrics,
    TimeProvider timeProvider,
    ILogger<TarpitStrategy> logger) : IBotResponseStrategy
{
    public StrategyType Type => StrategyType.Tarpit;

    public async Task ExecuteAsync(BotResponseContext context)
    {
        var http = context.HttpContext;

        if (!limiter.TryAcquire(context.ClientKey, context.Limits, out var lease))
        {
            logger.TarpitLimitReached(context.ClientKey);
            http.Abort();
            return;
        }

        using (lease)
        {
            metrics.TarpitStarted();
            var started = timeProvider.GetTimestamp();
            try
            {
                // Kestrel would otherwise terminate a deliberately slow response.
                http.Features.Get<IHttpMinResponseDataRateFeature>()?.MinDataRate = null;

                var response = http.Response;
                response.StatusCode = context.Options.StatusCode;
                response.ContentType = context.Options.ContentType ?? "application/octet-stream";
                response.Headers.CacheControl = "no-store";
                await response.StartAsync(http.RequestAborted);

                using var timer = new PeriodicTimer(context.Options.Interval, timeProvider);

                var buffer = new byte[1];
                while (await timer.WaitForNextTickAsync(http.RequestAborted))
                {
                    if (timeProvider.GetElapsedTime(started) >= context.Options.MaxDuration)
                    {
                        break;
                    }

                    RandomNumberGenerator.Fill(buffer);
                    await response.Body.WriteAsync(buffer, http.RequestAborted);
                    await response.Body.FlushAsync(http.RequestAborted);
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException)
            {
                // Client went away: the expected way for a tarpit to end.
            }
            finally
            {
                metrics.TarpitEnded();
                var elapsed = timeProvider.GetElapsedTime(started);
                logger.TarpitReleased(context.ClientKey, elapsed);
            }
        }
    }
}

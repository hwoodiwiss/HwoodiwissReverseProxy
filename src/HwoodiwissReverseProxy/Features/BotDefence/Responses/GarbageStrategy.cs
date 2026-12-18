using System.Security.Cryptography;

namespace HwoodiwissReverseProxy.Features.BotDefence.Responses;

internal sealed class GarbageStrategy : IBotResponseStrategy
{
    private const int ChunkSize = 8192;

    public StrategyType Type => StrategyType.Garbage;

    public async Task ExecuteAsync(BotResponseContext context)
    {
        var http = context.HttpContext;
        var options = context.Options;
        var length = RandomNumberGenerator.GetInt32(options.MinBytes, options.MaxBytes + 1);

        http.Response.StatusCode = options.StatusCode;
        http.Response.ContentType = options.ContentType ?? "application/octet-stream";
        http.Response.ContentLength = length;
        http.Response.Headers.CacheControl = "no-store";

        var buffer = new byte[Math.Min(length, ChunkSize)];
        var remaining = length;
        while (remaining > 0)
        {
            var count = Math.Min(remaining, buffer.Length);
            RandomNumberGenerator.Fill(buffer.AsSpan(0, count));
            await http.Response.Body.WriteAsync(buffer.AsMemory(0, count), http.RequestAborted);
            remaining -= count;
        }
    }
}

using System.Text;

namespace HwoodiwissReverseProxy.Features.BotDefence.Responses;

internal sealed class FakeContentStrategy : IBotResponseStrategy
{
    public StrategyType Type => StrategyType.Fake;

    public async Task ExecuteAsync(BotResponseContext context)
    {
        var http = context.HttpContext;
        var options = context.Options;
        var body = options.Profile switch
        {
            FakeProfile.Env => BuildFakeEnv(),
            FakeProfile.GitHead => "ref: refs/heads/main\n",
            _ => options.Body ?? string.Empty,
        };

        var bytes = Encoding.UTF8.GetBytes(body);
        http.Response.StatusCode = options.StatusCode;
        http.Response.ContentType = options.ContentType ?? "text/plain; charset=utf-8";
        http.Response.ContentLength = bytes.Length;
        http.Response.Headers.CacheControl = "no-store";
        await http.Response.Body.WriteAsync(bytes, http.RequestAborted);
    }

    // Values are unmistakably fake and unique per response so any later use can be traced back to it.
    private static string BuildFakeEnv() =>
        $"APP_ENV=production\nAPP_DEBUG=false\nDB_HOST=127.0.0.1\nDB_USERNAME=canary\nDB_PASSWORD=canary-{Guid.NewGuid():N}\nAPI_KEY=canary-{Guid.NewGuid():N}\n";
}

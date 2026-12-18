using Hwoodiwiss.Extensions.Hosting;
using HwoodiwissReverseProxy;
using HwoodiwissReverseProxy.Endpoints;
using HwoodiwissReverseProxy.Extensions;
using HwoodiwissReverseProxy.Features.BotDefence;
using Yarp.ReverseProxy.Configuration;

// Management app has to come first so that that is the host that WebApplicationFactory overrides
var mgmt = HwoodiwissApplication
    .CreateBuilder(args)
    .WithHttpJsonContexts(ApplicationJsonContext.Default)
    .ConfigureOptions(opt => opt.HostStaticAssets = true)
    .ConfigureMetrics(meterBuilder => meterBuilder.AddMeter("Yarp.ReverseProxy").AddMeter(BotDefenceFeature.MeterName))
    .ConfigureTracing(tracerBuilder => tracerBuilder.AddSource("Yarp.ReverseProxy"))
    .ConfigureManagement(out var managementUrls)
    .Build();

mgmt.MapProxyConfigurationEndpoints();
mgmt.MapFallbackToFile("index.html");

var proxy = HwoodiwissApplication
    .CreateBuilder(args)
    .ConfigureOptions(opt => opt.DisableDefaultEndpoints = true)
    .ConfigureProxy(mgmt.Services.GetRequiredService<IProxyConfigProvider>())
    .Build();

proxy.MapReverseProxy(pipeline =>
{
    pipeline.UseBotDefence();
    pipeline.UseSessionAffinity();
    pipeline.UseLoadBalancing();
    pipeline.UsePassiveHealthChecks();
});
proxy.MapBotDefenceFallback();

await Task.WhenAny([
    mgmt.RunAsync(managementUrls),
    proxy.RunAsync(),
]);

namespace HwoodiwissReverseProxy
{
    public partial class Program
    {

    }
}

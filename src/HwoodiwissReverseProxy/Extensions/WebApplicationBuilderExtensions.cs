using System.IO.Compression;
using System.Reflection;
using Hwoodiwiss.Extensions.Hosting;
using HwoodiwissReverseProxy.Features.BotDefence;
using HwoodiwissReverseProxy.Infrastructure;
using Microsoft.AspNetCore.StaticFiles;
using Yarp.ReverseProxy.Configuration;

namespace HwoodiwissReverseProxy.Extensions;

public static class WebApplicationBuilderExtensions
{
    public const string ProxyComponentName = "ReverseProxy";
    public const string ManagementComponentName = "Management";

    public static HwoodiwissApplicationBuilder ConfigureManagement(this HwoodiwissApplicationBuilder builder, out string managementUrls)
    {
        // This causes issues with MapStaticAssets at the moment
        // builder.WithName(ManagementComponentName);
        var managementUrlConfiguration = builder.Configuration.GetValue<string>("ManagementUrls");
        managementUrls = string.IsNullOrEmpty(managementUrlConfiguration) ? "http://*:18265" : managementUrlConfiguration;

        if (builder.Environment.IsDevelopment())
        {
            // In Development, add content type mappings for static files from ContentTypeMappingAttributes
            builder.Services.Configure<StaticFileOptions>(ConfigureStaticFileContentTypeMappings);
        }

        builder.Services.AddSingleton<InMemoryProxyConfigProvider>(sp =>
        {
            var seedProvider = new ConfigurationConfigProvider(sp.GetRequiredService<ILogger<ConfigurationConfigProvider>>(), builder.Configuration.GetSection("ReverseProxy"));
            var seedConfig = seedProvider.GetConfig();
            return new InMemoryProxyConfigProvider(seedConfig.Routes, seedConfig.Clusters);
        });
        builder.Services.AddSingleton<IProxyConfigProvider>(sp => sp.GetRequiredService<InMemoryProxyConfigProvider>());

        return builder;
    }

    public static HwoodiwissApplicationBuilder ConfigureProxy(this HwoodiwissApplicationBuilder builder, IProxyConfigProvider proxyConfigProvider)
    {
        builder.WithName(ProxyComponentName);
        builder.Services.AddSingleton(proxyConfigProvider);
        builder.Services.AddReverseProxy().AddBotDefence();

        return builder;
    }

    private static HwoodiwissApplicationBuilder WithName(this HwoodiwissApplicationBuilder builder, string applicationName)
    {
        builder.Environment.ApplicationName = $"{builder.Environment.ApplicationName}.{applicationName}";

        return builder;
    }

    private static void ConfigureStaticFileContentTypeMappings(StaticFileOptions options)
    {
        var contentTypeProvider = new FileExtensionContentTypeProvider();
        var buildContentTypeMappings = Assembly.GetExecutingAssembly().GetCustomAttributes<ContentTypeMappingAttribute>();
        var mappings = buildContentTypeMappings.ToDictionary(attr => attr.Pattern, attr => attr.ContentType.TrimStart('*'));
        foreach (var mapping in mappings)
        {
            contentTypeProvider.Mappings.Add(mapping.Key, mapping.Value);
        }

        options.ContentTypeProvider = contentTypeProvider;
    }
}

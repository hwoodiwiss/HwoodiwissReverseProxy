using System.Collections.Frozen;

namespace HwoodiwissReverseProxy.Features.BotDefence.Detection;

internal static class PathPresets
{
    private static readonly FrozenDictionary<string, string[]> Presets = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["SensitiveFiles"] =
        [
            "/**/.git/**",
            "/**/.svn/**",
            "/**/.hg/**",
            "/**/.env*",
            "/**/.aws/**",
            "/**/.ssh/**",
            "/**/.vscode/**",
            "/**/.idea/**",
            "/**/.htaccess",
            "/**/.htpasswd",
            "/**/.npmrc",
            "/**/.ds_store",
            "/**/id_rsa",
            "/**/wp-config.php*",
            "/**/appsettings*.json",
            "/**/docker-compose*.yml",
            "/**/*.sql",
            "/**/*.bak",
            "/**/*.pem",
        ],
        ["CmsProbes"] =
        [
            "/wp-admin/**",
            "/wp-login.php",
            "/wp-content/**",
            "/wp-includes/**",
            "/xmlrpc.php",
            "/phpmyadmin/**",
            "/pma/**",
            "/administrator/**",
            "/cgi-bin/**",
            "/boaform/**",
            "/vendor/phpunit/**",
            "/**/*.php",
        ],
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    public static bool TryGet(string name, out string[] patterns)
    {
        if (Presets.TryGetValue(name, out var found))
        {
            patterns = found;
            return true;
        }

        patterns = [];
        return false;
    }
}

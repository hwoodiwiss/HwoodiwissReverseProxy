namespace HwoodiwissReverseProxy.Features.BotDefence;

internal static partial class BotDefenceLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Bot defence: hostile request from {Client} ({Reason}) on {Path} [policy {Policy}, strikes {Strikes}]")]
    public static partial void Detected(this ILogger logger, string client, string reason, string path, string policy, int strikes);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot defence: applying {Strategy} to {Client}")]
    public static partial void Acting(this ILogger logger, string strategy, string client);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot defence (dry run): would apply {Strategy} to {Client}")]
    public static partial void DryRun(this ILogger logger, string strategy, string client);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot defence: tarpit released {Client} after {Duration}")]
    public static partial void TarpitReleased(this ILogger logger, string client, TimeSpan duration);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bot defence: tarpit limit reached for {Client}, aborting connection instead")]
    public static partial void TarpitLimitReached(this ILogger logger, string client);

    [LoggerMessage(Level = LogLevel.Error, Message = "Bot defence: configuration reload failed, keeping previous configuration")]
    public static partial void ReloadFailed(this ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bot defence: strategy {Strategy} is not configured, aborting connection")]
    public static partial void UnknownStrategy(this ILogger logger, string strategy);
}

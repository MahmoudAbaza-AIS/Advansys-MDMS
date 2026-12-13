namespace Advansys.HesSim;

/// <summary>High-performance log messages (CA1848).</summary>
internal static partial class Log
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Error, Message = "{Component} failed")]
    public static partial void Failed(ILogger logger, Exception exception, string component);

    [LoggerMessage(EventId = 2, Level = LogLevel.Warning, Message = "{Component}: {Text}")]
    public static partial void Warn(ILogger logger, Exception? exception, string component, string text);
}

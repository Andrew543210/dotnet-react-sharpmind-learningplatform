namespace SharpMind.Api.Infrastructure;

// Log messages generated at build time, so a level that is switched off costs no formatting.
public static partial class Log
{
    [LoggerMessage(Level = LogLevel.Error, Message = "Request failed. Trace identifier: {TraceId}")]
    public static partial void RequestFailed(this ILogger logger, Exception exception, string traceId);
}

namespace SharpMind.Api.Infrastructure;

// Log messages generated at build time, so a level that is switched off costs no formatting.
public static partial class Log
{
    [LoggerMessage(Level = LogLevel.Error, Message = "Request failed. Trace identifier: {TraceId}")]
    public static partial void RequestFailed(this ILogger logger, Exception exception, string traceId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Response failed after it started. Trace identifier: {TraceId}")]
    public static partial void ResponseFailed(this ILogger logger, Exception exception, string traceId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "AllowedHosts accepts any host name. Set AllowedHosts to the public host names of this site.")]
    public static partial void AnyHostAllowed(this ILogger logger);
}

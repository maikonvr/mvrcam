using Microsoft.Extensions.Logging;

namespace MVRCam.Services.Logging;

public static class FileLoggerExtensions
{
    public static ILoggingBuilder AddFileLogger(this ILoggingBuilder builder, LogLevel minLevel = LogLevel.Information)
    {
        builder.AddProvider(new FileLoggerProvider(minLevel));
        return builder;
    }
}

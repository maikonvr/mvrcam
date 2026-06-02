using System.IO;
using Microsoft.Extensions.Logging;
using MVRCam.Infrastructure;

namespace MVRCam.Services.Logging;

/// <summary>Logger que grava em arquivo diario %AppData%\MVRCam\logs\mvrcam-yyyyMMdd.log.</summary>
internal sealed class FileLogger(string categoryName, LogLevel minLevel) : ILogger
{
    private static readonly object _gate = new();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel >= minLevel && logLevel != LogLevel.None;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
        Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel)) return;

        var time = DateTimeOffset.Now;
        var line = $"{time:yyyy-MM-dd HH:mm:ss.fff} [{logLevel}] {categoryName}: {formatter(state, exception)}";
        if (exception is not null) line += Environment.NewLine + exception;

        var file = Path.Combine(AppPaths.LogsDirectory, $"mvrcam-{time:yyyyMMdd}.log");
        lock (_gate)
        {
            try { File.AppendAllText(file, line + Environment.NewLine); }
            catch { /* logging nao pode derrubar o app */ }
        }
    }
}

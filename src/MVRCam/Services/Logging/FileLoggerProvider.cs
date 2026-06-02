using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace MVRCam.Services.Logging;

public sealed class FileLoggerProvider(LogLevel minLevel) : ILoggerProvider
{
    private readonly ConcurrentDictionary<string, FileLogger> _loggers = new();

    public ILogger CreateLogger(string categoryName) =>
        _loggers.GetOrAdd(categoryName, name => new FileLogger(name, minLevel));

    public void Dispose() => _loggers.Clear();
}

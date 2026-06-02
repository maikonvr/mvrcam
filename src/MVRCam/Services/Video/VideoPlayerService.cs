using LibVLCSharp.Shared;
using Microsoft.Extensions.Logging;
using MVRCam.Models;
using MVRCam.Infrastructure;

namespace MVRCam.Services.Video;

public sealed class VideoPlayerService : IVideoPlayerService
{
    private readonly LibVLC _libVlc;
    private readonly AppConfig _config;
    private readonly ILoggerFactory _loggerFactory;
    private bool _disposed;

    public VideoPlayerService(AppConfig config, ILoggerFactory loggerFactory)
    {
        _config = config;
        _loggerFactory = loggerFactory;
        _libVlc = new LibVLC(VlcOptions.LibVlcArgs(config));
    }

    public LibVLC Native => _libVlc;

    public ICameraStreamSession CreateSession()
        => new CameraStreamSession(_libVlc, _config, _loggerFactory.CreateLogger<CameraStreamSession>());

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _libVlc.Dispose();
    }
}

using LibVLCSharp.Shared;
using Microsoft.Extensions.Logging;
using MVRCam.Models;

namespace MVRCam.Services.Video;

public sealed class VideoPlayerService : IVideoPlayerService
{
    private readonly LibVLC _libVlc;
    private readonly AppConfig _config;
    private readonly ILoggerFactory _loggerFactory;

    // O LibVLC e injetado e pertence ao container de DI (descartado uma unica vez por ele).
    // Por isso este servico NAO descarta o LibVLC, evitando double-dispose no encerramento.
    public VideoPlayerService(LibVLC libVlc, AppConfig config, ILoggerFactory loggerFactory)
    {
        _libVlc = libVlc;
        _config = config;
        _loggerFactory = loggerFactory;
    }

    public LibVLC Native => _libVlc;

    public ICameraStreamSession CreateSession()
        => new CameraStreamSession(_libVlc, _config, _loggerFactory.CreateLogger<CameraStreamSession>());

    public void Dispose()
    {
        // Nada a descartar: o LibVLC pertence ao container de DI.
    }
}

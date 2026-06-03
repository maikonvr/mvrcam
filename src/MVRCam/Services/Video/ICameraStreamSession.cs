using LibVLCSharp.Shared;
using MVRCam.Models;

namespace MVRCam.Services.Video;

/// <summary>Sessao de stream isolada de UMA camera. Dona de um MediaPlayer + Media.</summary>
public interface ICameraStreamSession : IDisposable
{
    /// <summary>MediaPlayer para o VideoView fazer attach (apenas a View toca nisto).</summary>
    MediaPlayer MediaPlayer { get; }

    event EventHandler<CameraConnectionState>? StateChanged;
    event EventHandler<string>? ErrorOccurred;

    CameraConnectionState State { get; }

    void Start(string rtspUrl);
    void Stop();

    /// <summary>Liga/desliga o audio do stream.</summary>
    void SetMuted(bool muted);

    /// <summary>Aplica zoom digital centralizado (1.0 = sem zoom).</summary>
    void SetZoom(double factor);
}

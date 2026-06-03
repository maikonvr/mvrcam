using LibVLCSharp.Shared;
using Microsoft.Extensions.Logging;
using MVRCam.Infrastructure;
using MVRCam.Models;

namespace MVRCam.Services.Video;

public sealed class CameraStreamSession : ICameraStreamSession
{
    private readonly LibVLC _libVlc;
    private readonly AppConfig _config;
    private readonly ILogger _logger;
    private Media? _media;
    private volatile bool _disposed;
    private bool _stoppedByUser;
    private volatile bool _desiredMuted;
    // double nao pode ser volatile em C#; em x64 a leitura/escrita e atomica e o estado e reaplicado no Playing.
    private double _desiredZoom = VlcZoom.MinZoom;

    public MediaPlayer MediaPlayer { get; }
    public CameraConnectionState State { get; private set; } = CameraConnectionState.Disconnected;

    public event EventHandler<CameraConnectionState>? StateChanged;
    public event EventHandler<string>? ErrorOccurred;

    public CameraStreamSession(LibVLC libVlc, AppConfig config, ILogger logger)
    {
        _libVlc = libVlc;
        _config = config;
        _logger = logger;
        MediaPlayer = new MediaPlayer(_libVlc) { EnableHardwareDecoding = false };

        MediaPlayer.Playing += (_, _) => OnPlaying();
        MediaPlayer.Buffering += (_, _) => { if (State != CameraConnectionState.Online) SetState(CameraConnectionState.Connecting); };
        MediaPlayer.EncounteredError += (_, _) => RaiseError("Erro ao reproduzir o stream.");
        MediaPlayer.EndReached += (_, _) =>
        {
            if (!_stoppedByUser) RaiseError("O stream foi encerrado.");
        };
    }

    public void Start(string rtspUrl)
    {
        if (_disposed) return;
        _stoppedByUser = false;
        SetState(CameraConnectionState.Connecting);
        try
        {
            DisposeMedia();
            _media = new Media(_libVlc, rtspUrl, FromType.FromLocation);
            foreach (var opt in VlcOptions.MediaOptions(_config))
                _media.AddOption(opt);

            MediaPlayer.Media = _media;
            MediaPlayer.Play();
            _logger.LogInformation("Stream iniciado");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falha ao iniciar stream");
            RaiseError("Nao foi possivel iniciar o stream.");
        }
    }

    public void Stop()
    {
        _stoppedByUser = true;
        try { MediaPlayer.Stop(); } catch { /* ignore */ }
        SetState(CameraConnectionState.Disconnected);
    }

    public void SetMuted(bool muted)
    {
        _desiredMuted = muted;
        ApplyDesiredState();
    }

    public void SetZoom(double factor)
    {
        _desiredZoom = VlcZoom.Clamp(factor);
        ApplyDesiredState();
    }

    /// <summary>No Playing: marca Online e reaplica mudo/zoom (sobrevive a reconexao).</summary>
    private void OnPlaying()
    {
        SetState(CameraConnectionState.Online);
        ApplyDesiredState();
    }

    /// <summary>Re-aplica mudo/zoom no MediaPlayer. Chamado no Playing e a cada mudanca.</summary>
    private void ApplyDesiredState()
    {
        if (_disposed) return;
        try
        {
            MediaPlayer.Mute = _desiredMuted;

            uint w = 0, h = 0;
            var crop = (_desiredZoom > VlcZoom.MinZoom && MediaPlayer.Size(0, ref w, ref h))
                ? VlcZoom.CropGeometry(w, h, _desiredZoom)
                : string.Empty;
            MediaPlayer.CropGeometry = crop;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Falha ao aplicar mudo/zoom no stream");
        }
    }

    private void SetState(CameraConnectionState state)
    {
        State = state;
        StateChanged?.Invoke(this, state);
    }

    private void RaiseError(string friendly)
    {
        SetState(CameraConnectionState.Error);
        ErrorOccurred?.Invoke(this, friendly);
    }

    private void DisposeMedia()
    {
        _media?.Dispose();
        _media = null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { MediaPlayer.Stop(); } catch { /* ignore */ }
        DisposeMedia();
        MediaPlayer.Dispose();
    }
}

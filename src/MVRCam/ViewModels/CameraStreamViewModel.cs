using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using MVRCam.Infrastructure;
using MVRCam.Models;
using MVRCam.Services.Security;
using MVRCam.Services.Video;

namespace MVRCam.ViewModels;

/// <summary>ViewModel de um tile do grid. Dona de UMA sessao de stream + reconexao.</summary>
public sealed partial class CameraStreamViewModel : ObservableObject, IDisposable
{
    private readonly IVideoPlayerService _playerService;
    private readonly ICredentialProtector _protector;
    private readonly ILogger<CameraStreamViewModel> _logger;
    private readonly AppConfig _config;

    private ICameraStreamSession? _session;
    private CancellationTokenSource? _reconnectCts;
    private int _attempt;
    private bool _stoppedByUser;
    private bool _disposed;

    public Camera Camera { get; }

    [ObservableProperty] private CameraConnectionState _state = CameraConnectionState.Disconnected;
    [ObservableProperty] private string _statusMessage = "Desconectada";
    [ObservableProperty] private bool _isMaximized;

    [ObservableProperty] private bool _isMuted = true;
    [ObservableProperty] private double _zoomFactor = VlcZoom.MinZoom;

    /// <summary>True somente quando o stream esta Online (habilita os controles de audio/zoom).</summary>
    public bool IsOnline => State == CameraConnectionState.Online;

    partial void OnStateChanged(CameraConnectionState value) => OnPropertyChanged(nameof(IsOnline));

    /// <summary>Pede ao tile para fazer attach do MediaPlayer no VideoView.</summary>
    public event EventHandler<ICameraStreamSession>? SessionReady;
    /// <summary>Pede maximizacao/restauracao (tratado pelo grid).</summary>
    public event EventHandler<CameraStreamViewModel>? MaximizeRequested;

    public CameraStreamViewModel(Camera camera, IVideoPlayerService playerService,
        ICredentialProtector protector, AppConfig config, ILogger<CameraStreamViewModel> logger)
    {
        Camera = camera;
        _playerService = playerService;
        _protector = protector;
        _config = config;
        _logger = logger;
    }

    public string CameraName => Camera.Name;

    /// <summary>MediaPlayer atual da sessao, para o tile (re)anexar ao VideoView. Null se sem sessao.</summary>
    public LibVLCSharp.Shared.MediaPlayer? CurrentMediaPlayer => _session?.MediaPlayer;

    [RelayCommand]
    public void Start()
    {
        if (_disposed) return;
        _stoppedByUser = false;
        EnsureSession();
        _attempt = 0;
        try
        {
            var pwd = string.IsNullOrEmpty(Camera.ProtectedPassword) ? null : _protector.Unprotect(Camera.ProtectedPassword);
            var url = RtspUrlBuilder.Build(Camera, pwd);
            _session!.Start(url);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao montar/iniciar URL da camera {Name}", CameraName);
            UpdateState(CameraConnectionState.Error, "URL invalida ou erro ao iniciar.");
        }
    }

    [RelayCommand]
    public void Stop()
    {
        _stoppedByUser = true;
        CancelReconnect();
        _session?.Stop();
        UpdateState(CameraConnectionState.Disconnected, "Parada pelo usuario");
    }

    [RelayCommand]
    private void Reconnect()
    {
        CancelReconnect();
        Start();
    }

    [RelayCommand]
    private void Maximize() => MaximizeRequested?.Invoke(this, this);

    [RelayCommand]
    private void ToggleMute()
    {
        IsMuted = !IsMuted;
        _session?.SetMuted(IsMuted);
    }

    [RelayCommand]
    private void ZoomIn()
    {
        ZoomFactor = VlcZoom.StepIn(ZoomFactor);
        _session?.SetZoom(ZoomFactor);
    }

    [RelayCommand]
    private void ZoomOut()
    {
        ZoomFactor = VlcZoom.StepOut(ZoomFactor);
        _session?.SetZoom(ZoomFactor);
    }

    [RelayCommand]
    private void ResetZoom()
    {
        ZoomFactor = VlcZoom.MinZoom;
        _session?.SetZoom(ZoomFactor);
    }

    private void EnsureSession()
    {
        if (_session is not null) return;
        _session = _playerService.CreateSession();
        _session.StateChanged += OnSessionStateChanged;
        _session.ErrorOccurred += OnSessionError;
        SessionReady?.Invoke(this, _session);
        _session.SetMuted(IsMuted);
        _session.SetZoom(ZoomFactor);
    }

    private void OnSessionStateChanged(object? sender, CameraConnectionState state)
    {
        if (state == CameraConnectionState.Online) _attempt = 0;
        UpdateState(state, state switch
        {
            CameraConnectionState.Connecting => "Conectando...",
            CameraConnectionState.Online => "Online",
            _ => StatusMessage
        });
    }

    private void OnSessionError(object? sender, string message)
    {
        UpdateState(CameraConnectionState.Error, message);
        if (!_stoppedByUser) ScheduleReconnect();
    }

    private void ScheduleReconnect()
    {
        if (_disposed || _stoppedByUser) return;
        CancelReconnect();
        _reconnectCts = new CancellationTokenSource();
        var token = _reconnectCts.Token;
        _attempt++;
        var delay = ReconnectionPolicy.DelayForAttempt(_attempt);
        _logger.LogWarning("Reconexao agendada (tentativa {Attempt}) em {Delay}s para {Name}",
            _attempt, delay.TotalSeconds, CameraName);
        UpdateState(CameraConnectionState.Reconnecting, $"Reconectando em {delay.TotalSeconds:0}s (tentativa {_attempt})");

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(delay, token);
                if (token.IsCancellationRequested || _stoppedByUser) return;
                Application.Current.Dispatcher.Invoke(StartReconnectAttempt);
            }
            catch (TaskCanceledException) { /* parada manual */ }
        }, token);
    }

    private void StartReconnectAttempt()
    {
        if (_disposed || _stoppedByUser) return;
        try
        {
            var pwd = string.IsNullOrEmpty(Camera.ProtectedPassword) ? null : _protector.Unprotect(Camera.ProtectedPassword);
            var url = RtspUrlBuilder.Build(Camera, pwd);
            _session!.Start(url);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falha na tentativa de reconexao da camera {Name}", CameraName);
            ScheduleReconnect();
        }
    }

    private void CancelReconnect()
    {
        _reconnectCts?.Cancel();
        _reconnectCts?.Dispose();
        _reconnectCts = null;
    }

    private void UpdateState(CameraConnectionState state, string message)
    {
        void Apply() { State = state; StatusMessage = message; }
        if (Application.Current?.Dispatcher.CheckAccess() ?? true) Apply();
        else Application.Current.Dispatcher.Invoke(Apply);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _stoppedByUser = true; // impede reconexao fantasma por callback nativo tardio
        CancelReconnect();
        if (_session is not null)
        {
            _session.StateChanged -= OnSessionStateChanged;
            _session.ErrorOccurred -= OnSessionError;
            _session.Dispose();
            _session = null;
        }
    }
}

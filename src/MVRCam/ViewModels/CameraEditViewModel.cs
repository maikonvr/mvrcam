using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using MVRCam.Infrastructure;
using MVRCam.Models;
using MVRCam.Services;
using MVRCam.Services.Security;
using MVRCam.Services.Video;

namespace MVRCam.ViewModels;

public sealed partial class CameraEditViewModel : ObservableObject
{
    private readonly ICredentialProtector _protector;
    private readonly ICameraConnectionTester _tester;
    private readonly ISettingsService _settings;
    private readonly ILogger<CameraEditViewModel> _logger;

    private readonly Camera _camera;
    private string _plainPassword = string.Empty; // senha digitada (memoria)

    public CameraEditViewModel(Camera camera, ICredentialProtector protector,
        ICameraConnectionTester tester, ISettingsService settings, ILogger<CameraEditViewModel> logger)
    {
        _camera = camera;
        _protector = protector;
        _tester = tester;
        _settings = settings;
        _logger = logger;

        Name = camera.Name;
        Host = camera.Host ?? string.Empty;
        Port = camera.Port;
        Username = camera.Username ?? string.Empty;
        RtspUrl = camera.RtspUrl ?? string.Empty;
        Manufacturer = camera.Manufacturer ?? string.Empty;
        Model = camera.Model ?? string.Empty;
        Notes = camera.Notes ?? string.Empty;
        IsEnabled = camera.IsEnabled;
        // senha protegida nao e exibida; campo comeca vazio
    }

    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private string _host = string.Empty;
    [ObservableProperty] private int _port = 554;
    [ObservableProperty] private string _username = string.Empty;
    [ObservableProperty] private string _rtspUrl = string.Empty;
    [ObservableProperty] private string _manufacturer = string.Empty;
    [ObservableProperty] private string _model = string.Empty;
    [ObservableProperty] private string _notes = string.Empty;
    [ObservableProperty] private bool _isEnabled = true;
    [ObservableProperty] private string _testStatus = string.Empty;
    [ObservableProperty] private bool _isTesting;

    public bool? DialogResult { get; private set; }
    public event EventHandler? RequestClose;

    /// <summary>Recebe a senha do PasswordBox (code-behind), pois PasswordBox nao e bindavel.</summary>
    public void SetPassword(string plain) => _plainPassword = plain ?? string.Empty;

    [RelayCommand]
    private async Task TestConnectionAsync()
    {
        try
        {
            IsTesting = true;
            TestStatus = "Testando...";
            var cfg = await _settings.LoadAsync();
            var pwd = string.IsNullOrEmpty(_plainPassword) && !string.IsNullOrEmpty(_camera.ProtectedPassword)
                ? _protector.Unprotect(_camera.ProtectedPassword)
                : _plainPassword;

            var probe = BuildCameraSnapshot();
            var url = RtspUrlBuilder.Build(probe, pwd);
            var result = await _tester.TestAsync(url, TimeSpan.FromSeconds(cfg.ConnectionTimeoutSeconds));
            TestStatus = result.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao testar conexao da camera");
            TestStatus = "Erro ao testar a conexao.";
        }
        finally { IsTesting = false; }
    }

    [RelayCommand]
    private void Save()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            TestStatus = "Informe um nome para a camera.";
            return;
        }

        _camera.Name = Name.Trim();
        _camera.Host = NullIfBlank(Host);
        _camera.Port = Port;
        _camera.Username = NullIfBlank(Username);
        _camera.RtspUrl = NullIfBlank(RtspUrl);
        _camera.Manufacturer = NullIfBlank(Manufacturer);
        _camera.Model = NullIfBlank(Model);
        _camera.Notes = NullIfBlank(Notes);
        _camera.IsEnabled = IsEnabled;

        // So reprotege a senha se o usuario digitou algo novo
        if (!string.IsNullOrEmpty(_plainPassword))
            _camera.ProtectedPassword = _protector.Protect(_plainPassword);

        DialogResult = true;
        RequestClose?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Cancel()
    {
        DialogResult = false;
        RequestClose?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Devolve a entidade editada (mesma instancia recebida).</summary>
    public Camera GetResult() => _camera;

    private Camera BuildCameraSnapshot() => new()
    {
        Host = NullIfBlank(Host), Port = Port, Username = NullIfBlank(Username),
        RtspUrl = NullIfBlank(RtspUrl)
    };

    private static string? NullIfBlank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}

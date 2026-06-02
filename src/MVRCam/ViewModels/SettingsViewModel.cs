using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MVRCam.Models;
using MVRCam.Services;

namespace MVRCam.ViewModels;

public sealed partial class SettingsViewModel(ISettingsService settings) : ObservableObject
{
    [ObservableProperty] private int _connectionTimeoutSeconds = 10;
    [ObservableProperty] private int _maxFastReconnectAttempts = 3;
    [ObservableProperty] private GridLayout _defaultLayout = GridLayout.Grid2x2;
    [ObservableProperty] private bool _autoStartStreams;
    [ObservableProperty] private bool _lowLatency = true;

    public GridLayout[] Layouts { get; } = [GridLayout.Single, GridLayout.Grid2x2, GridLayout.Grid3x3, GridLayout.Grid4x4];

    public event EventHandler? RequestClose;
    public bool? DialogResult { get; private set; }

    public async Task LoadAsync()
    {
        var cfg = await settings.LoadAsync();
        ConnectionTimeoutSeconds = cfg.ConnectionTimeoutSeconds;
        MaxFastReconnectAttempts = cfg.MaxFastReconnectAttempts;
        DefaultLayout = cfg.DefaultLayout;
        AutoStartStreams = cfg.AutoStartStreams;
        LowLatency = cfg.LowLatency;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var current = await settings.LoadAsync(); // preserva LastUsedLayout
        current.ConnectionTimeoutSeconds = ConnectionTimeoutSeconds;
        current.MaxFastReconnectAttempts = MaxFastReconnectAttempts;
        current.DefaultLayout = DefaultLayout;
        current.AutoStartStreams = AutoStartStreams;
        current.LowLatency = LowLatency;
        await settings.SaveAsync(current);
        DialogResult = true;
        RequestClose?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Cancel()
    {
        DialogResult = false;
        RequestClose?.Invoke(this, EventArgs.Empty);
    }
}

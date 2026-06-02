using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MVRCam.Models;
using MVRCam.Services;

namespace MVRCam.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly ISettingsService _settings;
    private readonly IDialogService _dialogs;

    public CameraListViewModel CameraList { get; }
    public CameraGridViewModel Grid { get; }

    [ObservableProperty] private string _systemStatus = "Pronto";

    public MainViewModel(CameraListViewModel cameraList, CameraGridViewModel grid, ISettingsService settings, IDialogService dialogs)
    {
        CameraList = cameraList;
        Grid = grid;
        _settings = settings;
        _dialogs = dialogs;
        CameraList.CameraActivated += (_, cam) => Grid.OpenCamera(cam);
        Grid.Tiles.CollectionChanged += (_, _) => UpdateSystemStatus();
        UpdateSystemStatus();
    }

    private void UpdateSystemStatus()
    {
        var total = Grid.Tiles.Count;
        SystemStatus = total == 0 ? "Nenhuma camera no grid" : $"{total} camera(s) no grid";
    }

    public async Task InitializeAsync()
    {
        var cfg = await _settings.LoadAsync();
        Grid.SetLayout(cfg.LastUsedLayout);
        await CameraList.LoadAsync();

        if (cfg.AutoStartStreams)
            foreach (var cam in CameraList.Cameras.Where(c => c.IsEnabled))
                Grid.OpenCamera(cam);
    }

    [RelayCommand] private void SetLayout1() => Grid.SetLayout(GridLayout.Single);
    [RelayCommand] private void SetLayout4() => Grid.SetLayout(GridLayout.Grid2x2);
    [RelayCommand] private void SetLayout9() => Grid.SetLayout(GridLayout.Grid3x3);
    [RelayCommand] private void SetLayout16() => Grid.SetLayout(GridLayout.Grid4x4);

    [RelayCommand] private void OpenSettings() => _dialogs.OpenSettings();
}

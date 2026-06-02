using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MVRCam.Models;
using MVRCam.Services;

namespace MVRCam.ViewModels;

public sealed partial class CameraGridViewModel(
    ICameraStreamViewModelFactory factory, ISettingsService settings) : ObservableObject
{
    public ObservableCollection<CameraStreamViewModel> Tiles { get; } = [];

    [ObservableProperty] private GridLayout _layout = GridLayout.Grid2x2;
    [ObservableProperty] private CameraStreamViewModel? _maximizedTile;

    public bool IsMaximized => MaximizedTile is not null;

    partial void OnLayoutChanged(GridLayout value)
    {
        _ = settings.SaveLastLayoutAsync(value);
    }

    public void SetLayout(GridLayout layout) => Layout = layout;

    /// <summary>Abre uma camera no grid (ou foca se ja estiver aberta).</summary>
    public void OpenCamera(Camera camera)
    {
        if (Tiles.Any(t => t.Camera.Id == camera.Id)) return;

        var capacity = Layout.Capacity();
        if (Tiles.Count >= capacity)
            RemoveTile(Tiles[0]); // libera a mais antiga para abrir a nova

        var vm = factory.Create(camera);
        vm.MaximizeRequested += OnMaximizeRequested;
        Tiles.Add(vm);
    }

    [RelayCommand]
    public void RemoveTile(CameraStreamViewModel? tile)
    {
        if (tile is null) return;
        if (MaximizedTile == tile) RestoreFromMaximized();
        tile.MaximizeRequested -= OnMaximizeRequested;
        Tiles.Remove(tile);
        tile.Dispose(); // libera VLC
    }

    private void OnMaximizeRequested(object? sender, CameraStreamViewModel tile)
    {
        if (MaximizedTile == tile) RestoreFromMaximized();
        else Maximize(tile);
    }

    public void Maximize(CameraStreamViewModel tile)
    {
        MaximizedTile = tile;
        tile.IsMaximized = true;
        OnPropertyChanged(nameof(IsMaximized));
    }

    [RelayCommand]
    public void RestoreFromMaximized()
    {
        if (MaximizedTile is not null) MaximizedTile.IsMaximized = false;
        MaximizedTile = null;
        OnPropertyChanged(nameof(IsMaximized));
    }

    /// <summary>Libera todas as sessoes (chamado no fechamento).</summary>
    public void DisposeAll()
    {
        foreach (var t in Tiles)
        {
            t.MaximizeRequested -= OnMaximizeRequested;
            t.Dispose();
        }
        Tiles.Clear();
    }
}

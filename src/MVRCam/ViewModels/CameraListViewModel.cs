using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using MVRCam.Data.Repositories;
using MVRCam.Models;
using MVRCam.Services;

namespace MVRCam.ViewModels;

public sealed partial class CameraListViewModel(
    ICameraRepository repo, IDialogService dialogs, ILogger<CameraListViewModel> logger) : ObservableObject
{
    public ObservableCollection<Camera> Cameras { get; } = [];

    [ObservableProperty] private Camera? _selectedCamera;

    /// <summary>Disparado quando o usuario quer abrir uma camera no grid.</summary>
    public event EventHandler<Camera>? CameraActivated;

    public async Task LoadAsync()
    {
        Cameras.Clear();
        foreach (var c in await repo.GetAllAsync())
            Cameras.Add(c);
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        var result = dialogs.EditCamera(new Camera());
        if (result is null) return;
        var saved = await repo.AddAsync(result);
        Cameras.Add(saved);
        logger.LogInformation("Camera cadastrada: {Name}", saved.Name);
    }

    [RelayCommand]
    private async Task EditAsync()
    {
        if (SelectedCamera is null) return;
        var result = dialogs.EditCamera(SelectedCamera);
        if (result is null) return;
        await repo.UpdateAsync(result);
        await LoadAsync();
        logger.LogInformation("Camera editada: {Name}", result.Name);
    }

    [RelayCommand]
    private async Task RemoveAsync()
    {
        if (SelectedCamera is null) return;
        if (!dialogs.Confirm($"Remover a camera '{SelectedCamera.Name}'? O cadastro sera apagado.", "Remover camera"))
            return;
        var id = SelectedCamera.Id;
        var name = SelectedCamera.Name;
        await repo.DeleteAsync(id);
        Cameras.Remove(SelectedCamera);
        logger.LogInformation("Camera removida: {Name}", name);
    }

    [RelayCommand]
    private void Activate(Camera? camera)
    {
        if (camera is not null) CameraActivated?.Invoke(this, camera);
    }
}

using CommunityToolkit.Mvvm.ComponentModel;

namespace MVRCam.ViewModels;

public sealed partial class MainViewModel(CameraListViewModel cameraList) : ObservableObject
{
    public CameraListViewModel CameraList { get; } = cameraList;

    public async Task InitializeAsync() => await CameraList.LoadAsync();
}

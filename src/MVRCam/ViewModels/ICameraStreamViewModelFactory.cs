using MVRCam.Models;

namespace MVRCam.ViewModels;

public interface ICameraStreamViewModelFactory
{
    CameraStreamViewModel Create(Camera camera);
}

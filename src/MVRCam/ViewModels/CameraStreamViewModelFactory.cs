using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MVRCam.Models;
using MVRCam.Services.Security;
using MVRCam.Services.Video;

namespace MVRCam.ViewModels;

public sealed class CameraStreamViewModelFactory(IServiceProvider sp) : ICameraStreamViewModelFactory
{
    public CameraStreamViewModel Create(Camera camera) => new(
        camera,
        sp.GetRequiredService<IVideoPlayerService>(),
        sp.GetRequiredService<ICredentialProtector>(),
        sp.GetRequiredService<AppConfig>(),
        sp.GetRequiredService<ILogger<CameraStreamViewModel>>());
}

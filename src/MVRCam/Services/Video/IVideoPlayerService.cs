namespace MVRCam.Services.Video;

/// <summary>Dono da instancia unica de LibVLC. Cria sessoes por camera.</summary>
public interface IVideoPlayerService : IDisposable
{
    ICameraStreamSession CreateSession();
}

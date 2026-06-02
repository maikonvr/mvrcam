using LibVLCSharp.Shared;

namespace MVRCam.Services.Video;

/// <summary>Dono da instancia unica de LibVLC. Cria sessoes por camera.</summary>
public interface IVideoPlayerService : IDisposable
{
    LibVLC Native { get; }

    ICameraStreamSession CreateSession();
}

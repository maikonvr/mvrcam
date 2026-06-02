namespace MVRCam.Onvif;

public interface IOnvifDiscoveryService
{
    /// <summary>Descobre cameras ONVIF na rede (WS-Discovery). Stub na v1.</summary>
    Task<IReadOnlyList<DiscoveredDevice>> DiscoverAsync(CancellationToken ct = default);

    /// <summary>Obtem a URL RTSP de um dispositivo ONVIF (Media profile). Stub na v1.</summary>
    Task<string?> GetStreamUriAsync(string deviceAddress, string? username, string? password, CancellationToken ct = default);
}

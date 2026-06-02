namespace MVRCam.Models;

public sealed class AppConfig
{
    public int ConnectionTimeoutSeconds { get; set; } = 10;
    public int MaxFastReconnectAttempts { get; set; } = 3;
    public GridLayout DefaultLayout { get; set; } = GridLayout.Grid2x2;
    public bool AutoStartStreams { get; set; } = false;
    public bool LowLatency { get; set; } = true;
    public GridLayout LastUsedLayout { get; set; } = GridLayout.Grid2x2;
}

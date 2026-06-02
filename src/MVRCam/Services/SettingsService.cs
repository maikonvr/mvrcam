using System.Globalization;
using MVRCam.Data.Repositories;
using MVRCam.Models;

namespace MVRCam.Services;

public sealed class SettingsService(IAppSettingsRepository repo) : ISettingsService
{
    private static class Keys
    {
        public const string Timeout = "connection.timeoutSeconds";
        public const string MaxFastReconnect = "reconnect.maxFastAttempts";
        public const string DefaultLayout = "layout.default";
        public const string AutoStart = "streams.autoStart";
        public const string LowLatency = "vlc.lowLatency";
        public const string LastLayout = "layout.last";
    }

    public async Task<AppConfig> LoadAsync(CancellationToken ct = default)
    {
        var all = await repo.GetAllAsync(ct);
        var cfg = new AppConfig();

        if (all.TryGetValue(Keys.Timeout, out var t) && int.TryParse(t, out var ti)) cfg.ConnectionTimeoutSeconds = ti;
        if (all.TryGetValue(Keys.MaxFastReconnect, out var m) && int.TryParse(m, out var mi)) cfg.MaxFastReconnectAttempts = mi;
        if (all.TryGetValue(Keys.DefaultLayout, out var d) && Enum.TryParse<GridLayout>(d, out var dl)) cfg.DefaultLayout = dl;
        if (all.TryGetValue(Keys.AutoStart, out var a) && bool.TryParse(a, out var ab)) cfg.AutoStartStreams = ab;
        if (all.TryGetValue(Keys.LowLatency, out var l) && bool.TryParse(l, out var lb)) cfg.LowLatency = lb;
        if (all.TryGetValue(Keys.LastLayout, out var ll) && Enum.TryParse<GridLayout>(ll, out var lll)) cfg.LastUsedLayout = lll;

        return cfg;
    }

    public async Task SaveAsync(AppConfig config, CancellationToken ct = default)
    {
        await repo.SetAsync(Keys.Timeout, config.ConnectionTimeoutSeconds.ToString(CultureInfo.InvariantCulture), ct);
        await repo.SetAsync(Keys.MaxFastReconnect, config.MaxFastReconnectAttempts.ToString(CultureInfo.InvariantCulture), ct);
        await repo.SetAsync(Keys.DefaultLayout, config.DefaultLayout.ToString(), ct);
        await repo.SetAsync(Keys.AutoStart, config.AutoStartStreams.ToString(), ct);
        await repo.SetAsync(Keys.LowLatency, config.LowLatency.ToString(), ct);
        await repo.SetAsync(Keys.LastLayout, config.LastUsedLayout.ToString(), ct);
    }

    public Task SaveLastLayoutAsync(GridLayout layout, CancellationToken ct = default)
        => repo.SetAsync(Keys.LastLayout, layout.ToString(), ct);
}

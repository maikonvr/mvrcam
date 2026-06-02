using FluentAssertions;
using MVRCam.Data.Repositories;
using MVRCam.Models;
using MVRCam.Services;
using Xunit;

namespace MVRCam.Tests.Services;

public class SettingsServiceTests
{
    private sealed class FakeSettingsRepo : IAppSettingsRepository
    {
        private readonly Dictionary<string, string?> _store = new();
        public Task<string?> GetAsync(string key, CancellationToken ct = default)
            => Task.FromResult(_store.GetValueOrDefault(key));
        public Task SetAsync(string key, string? value, CancellationToken ct = default)
        { _store[key] = value; return Task.CompletedTask; }
        public Task<IReadOnlyDictionary<string, string?>> GetAllAsync(CancellationToken ct = default)
            => Task.FromResult((IReadOnlyDictionary<string, string?>)_store);
    }

    [Fact]
    public async Task Load_Without_Saved_Values_Returns_Defaults()
    {
        var svc = new SettingsService(new FakeSettingsRepo());

        var cfg = await svc.LoadAsync();

        cfg.ConnectionTimeoutSeconds.Should().Be(10);
        cfg.MaxFastReconnectAttempts.Should().Be(3);
        cfg.DefaultLayout.Should().Be(GridLayout.Grid2x2);
        cfg.AutoStartStreams.Should().BeFalse();
        cfg.LowLatency.Should().BeTrue();
    }

    [Fact]
    public async Task Save_Then_Load_RoundTrips()
    {
        var svc = new SettingsService(new FakeSettingsRepo());
        var cfg = new AppConfig
        {
            ConnectionTimeoutSeconds = 7,
            MaxFastReconnectAttempts = 5,
            DefaultLayout = GridLayout.Grid4x4,
            AutoStartStreams = true,
            LowLatency = false,
            LastUsedLayout = GridLayout.Single
        };

        await svc.SaveAsync(cfg);
        var loaded = await svc.LoadAsync();

        loaded.Should().BeEquivalentTo(cfg);
    }
}

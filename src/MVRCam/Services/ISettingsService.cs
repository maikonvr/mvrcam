using MVRCam.Models;

namespace MVRCam.Services;

public interface ISettingsService
{
    /// <summary>Le todas as configuracoes do banco, aplicando defaults.</summary>
    Task<AppConfig> LoadAsync(CancellationToken ct = default);
    /// <summary>Persiste todas as configuracoes.</summary>
    Task SaveAsync(AppConfig config, CancellationToken ct = default);
    /// <summary>Persiste apenas o ultimo layout usado.</summary>
    Task SaveLastLayoutAsync(GridLayout layout, CancellationToken ct = default);
}

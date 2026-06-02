using MVRCam.Models;

namespace MVRCam.Data.Repositories;

public interface ICameraRepository
{
    Task<IReadOnlyList<Camera>> GetAllAsync(CancellationToken ct = default);
    Task<Camera?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<Camera> AddAsync(Camera camera, CancellationToken ct = default);
    Task UpdateAsync(Camera camera, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
}

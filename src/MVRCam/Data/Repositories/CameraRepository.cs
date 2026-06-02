using Microsoft.EntityFrameworkCore;
using MVRCam.Models;

namespace MVRCam.Data.Repositories;

public sealed class CameraRepository(IDbContextFactory<AppDbContext> factory) : ICameraRepository
{
    public async Task<IReadOnlyList<Camera>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Cameras.AsNoTracking().OrderBy(c => c.Name).ToListAsync(ct);
    }

    public async Task<Camera?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Cameras.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct);
    }

    public async Task<Camera> AddAsync(Camera camera, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var now = DateTime.UtcNow;
        camera.CreatedAt = now;
        camera.UpdatedAt = now;
        db.Cameras.Add(camera);
        await db.SaveChangesAsync(ct);
        return camera;
    }

    public async Task UpdateAsync(Camera camera, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        camera.UpdatedAt = DateTime.UtcNow;
        db.Cameras.Update(camera);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var entity = await db.Cameras.FindAsync([id], ct);
        if (entity is null) return;
        db.Cameras.Remove(entity);
        await db.SaveChangesAsync(ct);
    }
}

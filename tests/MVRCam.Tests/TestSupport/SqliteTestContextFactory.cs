using System;
using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MVRCam.Data;

namespace MVRCam.Tests.TestSupport;

/// <summary>
/// Fornece um IDbContextFactory&lt;AppDbContext&gt; apontando para um arquivo SQLite temporario.
/// Implementa IDisposable para apagar o arquivo no fim do teste.
/// </summary>
public sealed class SqliteTestContextFactory : IDbContextFactory<AppDbContext>, IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"mvrcam-test-{Guid.NewGuid():N}.db");
    private readonly DbContextOptions<AppDbContext> _options;

    public SqliteTestContextFactory()
    {
        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={_path}")
            .Options;
        using var db = CreateDbContext();
        db.Database.EnsureCreated();
    }

    public AppDbContext CreateDbContext() => new(_options);

    public void Dispose()
    {
        // Libera os handles do pool de conexoes do SQLite antes de remover o arquivo,
        // caso contrario o Windows mantem o arquivo bloqueado por outro processo.
        SqliteConnection.ClearAllPools();
        if (File.Exists(_path)) File.Delete(_path);
    }
}

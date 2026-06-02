using Microsoft.EntityFrameworkCore;
using MVRCam.Models;

namespace MVRCam.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Camera> Cameras => Set<Camera>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Camera>(e =>
        {
            e.HasKey(c => c.Id);
            e.Property(c => c.Name).IsRequired().HasMaxLength(200);
            e.Property(c => c.Port).HasDefaultValue(554);
            e.Property(c => c.IsEnabled).HasDefaultValue(true);
        });

        modelBuilder.Entity<AppSetting>(e =>
        {
            e.HasKey(s => s.Id);
            e.Property(s => s.Key).IsRequired().HasMaxLength(100);
            e.HasIndex(s => s.Key).IsUnique();
        });
    }
}

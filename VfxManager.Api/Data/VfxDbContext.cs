using Microsoft.EntityFrameworkCore;
using VfxManager.Core.Models;

namespace VfxManager.Api.Data;

/// <summary>
/// Контекст базы данных Entity Framework Core для хранения пресетов спецэффектов в SQLite.
/// </summary>
public class VfxDbContext : DbContext
{
    /// <summary>
    /// Набор записей пресетов спецэффектов.
    /// </summary>
    public DbSet<VfxPreset> Presets => Set<VfxPreset>();

    /// <summary>
    /// Инициализирует контекст с заданными параметрами подключения.
    /// </summary>
    /// <param name="options">Параметры конфигурации DbContext.</param>
    public VfxDbContext(DbContextOptions<VfxDbContext> options) : base(options)
    {
    }

    /// <summary>
    /// Настраивает схему таблицы пресетов и ограничения полей.
    /// </summary>
    /// <param name="modelBuilder">Построитель модели EF Core.</param>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<VfxPreset>(entity =>
        {
            entity.ToTable("VfxPresets");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Name).IsRequired().HasMaxLength(100);
            entity.Property(p => p.Tags).HasMaxLength(200);
            entity.Property(p => p.Notes).HasMaxLength(1000);
        });
    }
}

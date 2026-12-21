using Microsoft.EntityFrameworkCore;
using VfxManager.Core.Interfaces;
using VfxManager.Core.Models;

namespace VfxManager.Api.Data;

/// <summary>
/// Реализация репозитория пресетов поверх SQLite и Entity Framework Core.
/// </summary>
public class SqlitePresetRepository : IPresetRepository
{
    private readonly VfxDbContext _context;

    /// <summary>
    /// Инициализирует репозиторий с экземпляром контекста БД.
    /// </summary>
    /// <param name="context">Контекст базы данных SQLite.</param>
    public SqlitePresetRepository(VfxDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    /// <inheritdoc />
    public Task<List<VfxPreset>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return _context.Presets.AsNoTracking().ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public Task<VfxPreset?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return _context.Presets.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<VfxPreset> AddAsync(VfxPreset preset, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preset);
        preset.Id = 0;
        _context.Presets.Add(preset);
        await _context.SaveChangesAsync(cancellationToken);
        return preset;
    }

    /// <inheritdoc />
    public async Task<bool> UpdateAsync(VfxPreset preset, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preset);
        var existing = await _context.Presets.FirstOrDefaultAsync(p => p.Id == preset.Id, cancellationToken);
        if (existing is null)
        {
            return false;
        }

        existing.Name = preset.Name;
        existing.Category = preset.Category;
        existing.Engine = preset.Engine;
        existing.Platform = preset.Platform;
        existing.MaxParticles = preset.MaxParticles;
        existing.DurationSeconds = preset.DurationSeconds;
        existing.OverdrawLayers = preset.OverdrawLayers;
        existing.ShaderComplexity = preset.ShaderComplexity;
        existing.PrimaryColorHex = preset.PrimaryColorHex;
        existing.VisualStyle = preset.VisualStyle;
        existing.PreviewMediaPath = preset.PreviewMediaPath;
        existing.SourceAssetPath = preset.SourceAssetPath;
        existing.Tags = preset.Tags;
        existing.Notes = preset.Notes;
        existing.UpdatedAtUtc = preset.UpdatedAtUtc;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var existing = await _context.Presets.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (existing is null)
        {
            return false;
        }

        _context.Presets.Remove(existing);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <inheritdoc />
    public async Task ReplaceAllAsync(IEnumerable<VfxPreset> presets, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(presets);

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        var current = await _context.Presets.ToListAsync(cancellationToken);
        _context.Presets.RemoveRange(current);
        await _context.SaveChangesAsync(cancellationToken);

        foreach (var preset in presets)
        {
            _context.Presets.Add(preset.Clone());
        }

        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}

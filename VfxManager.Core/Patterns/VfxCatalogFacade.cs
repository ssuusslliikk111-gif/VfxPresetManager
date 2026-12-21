using VfxManager.Core.Interfaces;
using VfxManager.Core.Models;
using VfxManager.Core.Patterns;

namespace VfxManager.Core.Patterns;

/// <summary>
/// Фасад управления каталогом спецэффектов (паттерн «Фасад» / Facade).
/// Объединяет валидацию, расчёт производительности, историю откатов и доступ к репозиторию.
/// </summary>
public class VfxCatalogFacade : IVfxCatalogFacade
{
    private readonly IPresetRepository _repository;
    private readonly IPresetValidator _validator;
    private readonly IPerformanceEvaluator _evaluator;
    private readonly ICatalogHistory _history;

    /// <summary>
    /// Инициализирует фасад каталога с необходимыми зависимостями.
    /// </summary>
    /// <param name="repository">Репозиторий хранения пресетов.</param>
    /// <param name="validator">Валидатор параметров пресета.</param>
    /// <param name="evaluator">Сервис расчёта нагрузки на платформу.</param>
    /// <param name="history">Опекун истории снимков для отмены действий.</param>
    public VfxCatalogFacade(
        IPresetRepository repository,
        IPresetValidator validator,
        IPerformanceEvaluator evaluator,
        ICatalogHistory history)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _evaluator = evaluator ?? throw new ArgumentNullException(nameof(evaluator));
        _history = history ?? throw new ArgumentNullException(nameof(history));
    }

    /// <inheritdoc />
    public bool CanUndo => _history.CanUndo;

    /// <inheritdoc />
    public async Task<List<VfxPreset>> GetPresetsAsync(PresetFilter? filter = null, CancellationToken cancellationToken = default)
    {
        var items = await _repository.GetAllAsync(cancellationToken);
        return ApplyFilter(items, filter);
    }

    /// <inheritdoc />
    public Task<VfxPreset?> GetPresetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return _repository.GetByIdAsync(id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<OperationResult<VfxPreset>> CreatePresetAsync(VfxPreset preset, CancellationToken cancellationToken = default)
    {
        var validation = _validator.Validate(preset);
        if (!validation.IsValid)
        {
            return OperationResult<VfxPreset>.Failure("Ошибка валидации данных пресета.", validation.Errors);
        }

        await SaveSnapshotAsync($"Добавление «{preset.Name.Trim()}»", cancellationToken);

        preset.Name = preset.Name.Trim();
        preset.Tags = preset.Tags?.Trim() ?? string.Empty;
        preset.Notes = preset.Notes?.Trim() ?? string.Empty;
        preset.UpdatedAtUtc = DateTime.UtcNow;

        var created = await _repository.AddAsync(preset, cancellationToken);
        return OperationResult<VfxPreset>.Success(created);
    }

    /// <inheritdoc />
    public async Task<OperationResult<VfxPreset>> UpdatePresetAsync(VfxPreset preset, CancellationToken cancellationToken = default)
    {
        var validation = _validator.Validate(preset);
        if (!validation.IsValid)
        {
            return OperationResult<VfxPreset>.Failure("Ошибка валидации данных пресета.", validation.Errors);
        }

        var existing = await _repository.GetByIdAsync(preset.Id, cancellationToken);
        if (existing is null)
        {
            return OperationResult<VfxPreset>.Failure($"Пресет с ID={preset.Id} не найден.");
        }

        await SaveSnapshotAsync($"Изменение «{existing.Name}»", cancellationToken);

        preset.Name = preset.Name.Trim();
        preset.Tags = preset.Tags?.Trim() ?? string.Empty;
        preset.Notes = preset.Notes?.Trim() ?? string.Empty;
        preset.UpdatedAtUtc = DateTime.UtcNow;

        var updated = await _repository.UpdateAsync(preset, cancellationToken);
        return updated
            ? OperationResult<VfxPreset>.Success(preset)
            : OperationResult<VfxPreset>.Failure("Не удалось обновить запись в хранилище.");
    }

    /// <inheritdoc />
    public async Task<OperationResult<bool>> DeletePresetAsync(int id, CancellationToken cancellationToken = default)
    {
        var existing = await _repository.GetByIdAsync(id, cancellationToken);
        if (existing is null)
        {
            return OperationResult<bool>.Failure($"Пресет с ID={id} не найден.");
        }

        await SaveSnapshotAsync($"Удаление «{existing.Name}»", cancellationToken);

        var deleted = await _repository.DeleteAsync(id, cancellationToken);
        return deleted
            ? OperationResult<bool>.Success(true)
            : OperationResult<bool>.Failure("Не удалось удалить запись.");
    }

    /// <inheritdoc />
    public async Task<OperationResult<string>> UndoLastChangeAsync(CancellationToken cancellationToken = default)
    {
        var memento = _history.Pop();
        if (memento is null)
        {
            return OperationResult<string>.Failure("Нет доступных действий для отмены.");
        }

        await _repository.ReplaceAllAsync(memento.GetState(), cancellationToken);
        return OperationResult<string>.Success($"Отменено: {memento.ActionDescription}");
    }

    /// <inheritdoc />
    public PerformanceReport EvaluatePreset(VfxPreset preset)
    {
        return _evaluator.Evaluate(preset);
    }

    /// <summary>
    /// Сохраняет снимок текущего состояния каталога перед модифицирующей операцией.
    /// </summary>
    /// <param name="description">Описание предстоящего действия.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    private async Task SaveSnapshotAsync(string description, CancellationToken cancellationToken)
    {
        var current = await _repository.GetAllAsync(cancellationToken);
        _history.Push(new CatalogMemento(current, description));
    }

    /// <summary>
    /// Фильтрует список пресетов по заданным критериям поиска.
    /// </summary>
    /// <param name="presets">Исходный список пресетов.</param>
    /// <param name="filter">Критерии фильтрации.</param>
    /// <returns>Отфильтрованный и отсортированный список пресетов.</returns>
    private static List<VfxPreset> ApplyFilter(List<VfxPreset> presets, PresetFilter? filter)
    {
        IEnumerable<VfxPreset> query = presets;

        if (filter is not null)
        {
            if (!string.IsNullOrWhiteSpace(filter.SearchText))
            {
                string term = filter.SearchText.Trim();
                query = query.Where(p =>
                    p.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    p.Tags.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    p.Notes.Contains(term, StringComparison.OrdinalIgnoreCase));
            }

            if (filter.Category.HasValue)
            {
                query = query.Where(p => p.Category == filter.Category.Value);
            }

            if (filter.Engine.HasValue)
            {
                query = query.Where(p => p.Engine == filter.Engine.Value);
            }

            if (filter.Platform.HasValue)
            {
                query = query.Where(p => p.Platform == filter.Platform.Value);
            }
        }

        return query.OrderByDescending(p => p.UpdatedAtUtc).ThenBy(p => p.Name).ToList();
    }
}

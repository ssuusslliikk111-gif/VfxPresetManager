using VfxManager.Core.Models;
using VfxManager.Core.Patterns;

namespace VfxManager.Core.Interfaces;

/// <summary>
/// Контракт хранилища пресетов спецэффектов (принцип инверсии зависимостей SOLID).
/// </summary>
public interface IPresetRepository
{
    /// <summary>
    /// Возвращает список всех пресетов из хранилища.
    /// </summary>
    /// <param name="cancellationToken">Токен отмены асинхронной операции.</param>
    /// <returns>Коллекция всех сохранённых пресетов.</returns>
    Task<List<VfxPreset>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Находит пресет по его идентификатору.
    /// </summary>
    /// <param name="id">Идентификатор искомого пресета.</param>
    /// <param name="cancellationToken">Токен отмены асинхронной операции.</param>
    /// <returns>Найденный пресет либо null, если запись отсутствует.</returns>
    Task<VfxPreset?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Добавляет новый пресет в хранилище.
    /// </summary>
    /// <param name="preset">Добавляемый пресет.</param>
    /// <param name="cancellationToken">Токен отмены асинхронной операции.</param>
    /// <returns>Сохранённый пресет с присвоенным идентификатором.</returns>
    Task<VfxPreset> AddAsync(VfxPreset preset, CancellationToken cancellationToken = default);

    /// <summary>
    /// Обновляет существующий пресет в хранилище.
    /// </summary>
    /// <param name="preset">Пресет с обновлёнными данными.</param>
    /// <param name="cancellationToken">Токен отмены асинхронной операции.</param>
    /// <returns>True, если запись найдена и обновлена; иначе false.</returns>
    Task<bool> UpdateAsync(VfxPreset preset, CancellationToken cancellationToken = default);

    /// <summary>
    /// Удаляет пресет по идентификатору.
    /// </summary>
    /// <param name="id">Идентификатор удаляемого пресета.</param>
    /// <param name="cancellationToken">Токен отмены асинхронной операции.</param>
    /// <returns>True, если запись была удалена; иначе false.</returns>
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Полностью заменяет содержимое хранилища указанным снимком пресетов (для операции отката).
    /// </summary>
    /// <param name="presets">Список пресетов для восстановления.</param>
    /// <param name="cancellationToken">Токен отмены асинхронной операции.</param>
    Task ReplaceAllAsync(IEnumerable<VfxPreset> presets, CancellationToken cancellationToken = default);
}

/// <summary>
/// Контракт валидатора параметров пресета спецэффекта.
/// </summary>
public interface IPresetValidator
{
    /// <summary>
    /// Проверяет корректность всех полей пресета.
    /// </summary>
    /// <param name="preset">Проверяемый пресет.</param>
    /// <returns>Объект <see cref="ValidationResult"/> со списком ошибок.</returns>
    ValidationResult Validate(VfxPreset preset);
}

/// <summary>
/// Контракт сервиса расчёта нагрузки эффекта на целевую платформу.
/// </summary>
public interface IPerformanceEvaluator
{
    /// <summary>
    /// Вычисляет нагрузку пресета и формирует рекомендации по оптимизации.
    /// </summary>
    /// <param name="preset">Анализируемый пресет спецэффекта.</param>
    /// <returns>Подробный отчёт <see cref="PerformanceReport"/>.</returns>
    PerformanceReport Evaluate(VfxPreset preset);
}

/// <summary>
/// Контракт опекуна истории снимков каталога (паттерн «Хранитель»).
/// </summary>
public interface ICatalogHistory
{
    /// <summary>
    /// Признак наличия сохранённых снимков для отмены.
    /// </summary>
    bool CanUndo { get; }

    /// <summary>
    /// Количество снимков в истории.
    /// </summary>
    int Count { get; }

    /// <summary>
    /// Сохраняет снимок состояния каталога в стек истории.
    /// </summary>
    /// <param name="memento">Снимок состояния каталога.</param>
    void Push(CatalogMemento memento);

    /// <summary>
    /// Извлекает последний снимок состояния каталога.
    /// </summary>
    /// <returns>Последний <see cref="CatalogMemento"/> либо null, если история пуста.</returns>
    CatalogMemento? Pop();

    /// <summary>
    /// Очищает стек сохранённых состояний.
    /// </summary>
    void Clear();
}

/// <summary>
/// Контракт фасада управления каталогом спецэффектов (паттерн «Фасад»).
/// </summary>
public interface IVfxCatalogFacade
{
    /// <summary>
    /// Признак доступности отмены последнего изменения.
    /// </summary>
    bool CanUndo { get; }

    /// <summary>
    /// Возвращает отфильтрованный список пресетов.
    /// </summary>
    /// <param name="filter">Параметры поиска и фильтрации.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Список пресетов, удовлетворяющих фильтру.</returns>
    Task<List<VfxPreset>> GetPresetsAsync(PresetFilter? filter = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Возвращает пресет по идентификатору.
    /// </summary>
    /// <param name="id">Идентификатор пресета.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Найденный пресет либо null.</returns>
    Task<VfxPreset?> GetPresetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Валидирует и создаёт новый пресет с сохранением точки отката.
    /// </summary>
    /// <param name="preset">Создаваемый пресет.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Результат операции с созданным пресетом.</returns>
    Task<OperationResult<VfxPreset>> CreatePresetAsync(VfxPreset preset, CancellationToken cancellationToken = default);

    /// <summary>
    /// Валидирует и обновляет существующий пресет с сохранением точки отката.
    /// </summary>
    /// <param name="preset">Обновляемый пресет.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Результат операции с обновлённым пресетом.</returns>
    Task<OperationResult<VfxPreset>> UpdatePresetAsync(VfxPreset preset, CancellationToken cancellationToken = default);

    /// <summary>
    /// Удаляет пресет по идентификатору с сохранением точки отката.
    /// </summary>
    /// <param name="id">Идентификатор удаляемого пресета.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Результат операции удаления.</returns>
    Task<OperationResult<bool>> DeletePresetAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Отменяет последнее изменение каталога, восстанавливая предыдущий снимок.
    /// </summary>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Результат операции с описанием отменённого действия.</returns>
    Task<OperationResult<string>> UndoLastChangeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Оценивает нагрузку указанного пресета на целевую платформу.
    /// </summary>
    /// <param name="preset">Пресет для анализа.</param>
    /// <returns>Отчёт о производительности.</returns>
    PerformanceReport EvaluatePreset(VfxPreset preset);
}

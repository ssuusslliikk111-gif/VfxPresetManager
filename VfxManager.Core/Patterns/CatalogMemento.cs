using VfxManager.Core.Interfaces;
using VfxManager.Core.Models;

namespace VfxManager.Core.Patterns;

/// <summary>
/// Снимок состояния каталога пресетов (паттерн «Хранитель» / Memento).
/// </summary>
public sealed class CatalogMemento
{
    private readonly List<VfxPreset> _snapshot;

    /// <summary>
    /// Описание действия, перед которым был создан снимок.
    /// </summary>
    public string ActionDescription { get; }

    /// <summary>
    /// Момент создания снимка (UTC).
    /// </summary>
    public DateTime CreatedAtUtc { get; }

    /// <summary>
    /// Инициализирует новый снимок состояния каталога.
    /// </summary>
    /// <param name="presets">Текущая коллекция пресетов.</param>
    /// <param name="actionDescription">Краткое описание операции.</param>
    public CatalogMemento(IEnumerable<VfxPreset> presets, string actionDescription)
    {
        ArgumentNullException.ThrowIfNull(presets);
        _snapshot = presets.Select(p => p.Clone()).ToList();
        ActionDescription = string.IsNullOrWhiteSpace(actionDescription) ? "Изменение каталога" : actionDescription;
        CreatedAtUtc = DateTime.UtcNow;
    }

    /// <summary>
    /// Возвращает независимую копию сохранённого списка пресетов.
    /// </summary>
    /// <returns>Список клонированных пресетов.</returns>
    public List<VfxPreset> GetState()
    {
        return _snapshot.Select(p => p.Clone()).ToList();
    }
}

/// <summary>
/// Опекун истории снимков каталога (Caretaker в паттерне «Хранитель»).
/// </summary>
public class CatalogHistory : ICatalogHistory
{
    private readonly Stack<CatalogMemento> _undoStack = new();
    private readonly int _maxDepth;

    /// <summary>
    /// Инициализирует историю снимков с заданной глубиной стека.
    /// </summary>
    /// <param name="maxDepth">Максимальное количество хранимых шагов отмены.</param>
    public CatalogHistory(int maxDepth = 20)
    {
        _maxDepth = Math.Max(1, maxDepth);
    }

    /// <inheritdoc />
    public bool CanUndo => _undoStack.Count > 0;

    /// <inheritdoc />
    public int Count => _undoStack.Count;

    /// <inheritdoc />
    public void Push(CatalogMemento memento)
    {
        ArgumentNullException.ThrowIfNull(memento);

        if (_undoStack.Count >= _maxDepth)
        {
            var trimmed = _undoStack.Take(_maxDepth - 1).Reverse().ToList();
            _undoStack.Clear();
            foreach (var item in trimmed)
            {
                _undoStack.Push(item);
            }
        }

        _undoStack.Push(memento);
    }

    /// <inheritdoc />
    public CatalogMemento? Pop()
    {
        return _undoStack.Count > 0 ? _undoStack.Pop() : null;
    }

    /// <inheritdoc />
    public void Clear()
    {
        _undoStack.Clear();
    }
}

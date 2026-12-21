using System.IO;
using System.Text.Json;
using VfxManager.Core.Models;

namespace VfxManager.Wpf.Services;

/// <summary>
/// Состояние пользовательского интерфейса, сохраняемое между перезапусками приложения.
/// </summary>
public class UiStateSnapshot
{
    /// <summary>Последняя строка поиска.</summary>
    public string SearchText { get; set; } = string.Empty;

    /// <summary>Выбранный фильтр категории.</summary>
    public VfxCategory? SelectedCategoryFilter { get; set; }

    /// <summary>Выбранный фильтр движка.</summary>
    public EngineType? SelectedEngineFilter { get; set; }

    /// <summary>Выбранный фильтр платформы.</summary>
    public TargetPlatform? SelectedPlatformFilter { get; set; }

    /// <summary>Идентификатор последнего открытого пресета.</summary>
    public int? LastSelectedPresetId { get; set; }

    /// <summary>Ширина главного окна.</summary>
    public double WindowWidth { get; set; } = 1240;

    /// <summary>Высота главного окна.</summary>
    public double WindowHeight { get; set; } = 780;
}

/// <summary>
/// Контракт сервиса сохранения и восстановления состояния WPF-приложения.
/// </summary>
public interface IAppStateService
{
    /// <summary>
    /// Загружает сохранённое состояние интерфейса из JSON-файла.
    /// </summary>
    /// <returns>Восстановленный снимок состояния либо значения по умолчанию.</returns>
    UiStateSnapshot Load();

    /// <summary>
    /// Сохраняет текущее состояние интерфейса в JSON-файл.
    /// </summary>
    /// <param name="snapshot">Снимок состояния для сохранения.</param>
    void Save(UiStateSnapshot snapshot);
}

/// <summary>
/// Сервис сохранения и восстановления состояния интерфейса в локальном JSON-файле.
/// </summary>
public class AppStateService : IAppStateService
{
    private readonly string _filePath;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    /// <summary>
    /// Инициализирует сервис хранения состояния приложения.
    /// </summary>
    /// <param name="filePath">Необязательный путь к файлу состояния.</param>
    public AppStateService(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(AppContext.BaseDirectory, "app_state.json");
    }

    /// <inheritdoc />
    public UiStateSnapshot Load()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return new UiStateSnapshot();
            }

            string json = File.ReadAllText(_filePath);
            return JsonSerializer.Deserialize<UiStateSnapshot>(json) ?? new UiStateSnapshot();
        }
        catch
        {
            return new UiStateSnapshot();
        }
    }

    /// <inheritdoc />
    public void Save(UiStateSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        string json = JsonSerializer.Serialize(snapshot, JsonOptions);
        File.WriteAllText(_filePath, json);
    }
}

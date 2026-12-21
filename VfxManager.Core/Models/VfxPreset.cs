namespace VfxManager.Core.Models;

/// <summary>
/// Модель пресета визуального спецэффекта (VFX).
/// </summary>
public class VfxPreset
{
    /// <summary>
    /// Уникальный идентификатор пресета в базе данных.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Название спецэффекта.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Категория спецэффекта.
    /// </summary>
    public VfxCategory Category { get; set; }

    /// <summary>
    /// Целевой движок и пайплайн рендеринга.
    /// </summary>
    public EngineType Engine { get; set; }

    /// <summary>
    /// Целевая платформа запуска эффекта.
    /// </summary>
    public TargetPlatform Platform { get; set; }

    /// <summary>
    /// Максимальное количество одновременно активных частиц.
    /// </summary>
    public int MaxParticles { get; set; }

    /// <summary>
    /// Длительность одного цикла эффекта в секундах.
    /// </summary>
    public double DurationSeconds { get; set; }

    /// <summary>
    /// Количество слоёв прозрачности (влияет на Overdraw).
    /// </summary>
    public int OverdrawLayers { get; set; }

    /// <summary>
    /// Субъективная сложность шейдера по шкале от 1 до 5.
    /// </summary>
    public int ShaderComplexity { get; set; } = 1;

    /// <summary>
    /// Основной цвет спецэффекта в формате HEX (например, #B8FF00).
    /// </summary>
    public string PrimaryColorHex { get; set; } = "#B8FF00";

    /// <summary>
    /// Визуальный стиль 3D-симуляции спецэффекта.
    /// </summary>
    public VfxStyle VisualStyle { get; set; } = VfxStyle.Sparks;

    /// <summary>
    /// Путь к локальному файлу превью (MP4, PNG, JPG), привязанному к эффекту.
    /// </summary>
    public string PreviewMediaPath { get; set; } = string.Empty;

    /// <summary>
    /// Путь к исходному файлу ассета (.prefab, .cs, .hlsl), найденному при сканировании.
    /// </summary>
    public string SourceAssetPath { get; set; } = string.Empty;

    /// <summary>
    /// Теги для быстрого поиска (через запятую).
    /// </summary>
    public string Tags { get; set; } = string.Empty;

    /// <summary>
    /// Технические заметки и рекомендации по настройке эффекта.
    /// </summary>
    public string Notes { get; set; } = string.Empty;

    /// <summary>
    /// Дата и время последнего обновления записи (UTC).
    /// </summary>
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Создаёт глубокую копию текущего пресета для безопасного хранения в снимках состояния.
    /// </summary>
    /// <returns>Новый экземпляр <see cref="VfxPreset"/> с идентичными значениями полей.</returns>
    public VfxPreset Clone()
    {
        return new VfxPreset
        {
            Id = Id,
            Name = Name,
            Category = Category,
            Engine = Engine,
            Platform = Platform,
            MaxParticles = MaxParticles,
            DurationSeconds = DurationSeconds,
            OverdrawLayers = OverdrawLayers,
            ShaderComplexity = ShaderComplexity,
            PrimaryColorHex = PrimaryColorHex,
            VisualStyle = VisualStyle,
            PreviewMediaPath = PreviewMediaPath,
            SourceAssetPath = SourceAssetPath,
            Tags = Tags,
            Notes = Notes,
            UpdatedAtUtc = UpdatedAtUtc
        };
    }
}

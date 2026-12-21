namespace VfxManager.Core.Models;

/// <summary>
/// Категория визуального спецэффекта.
/// </summary>
public enum VfxCategory
{
    /// <summary>Системы частиц (искры, дым, огонь, всплески).</summary>
    Particles = 0,

    /// <summary>Шейдерные эффекты (голограммы, искажения, растворение).</summary>
    Shader = 1,

    /// <summary>Динамическое освещение и объёмный свет.</summary>
    Lighting = 2,

    /// <summary>Эффекты постобработки (Bloom, хроматическая аберрация, виньетка).</summary>
    PostProcessing = 3,

    /// <summary>Комбинированный эффект (частицы + шейдер + свет).</summary>
    Combined = 4
}

/// <summary>
/// Игровой движок и графический пайплайн.
/// </summary>
public enum EngineType
{
    /// <summary>Unity Universal Render Pipeline.</summary>
    UnityUrp = 0,

    /// <summary>Unity High Definition Render Pipeline.</summary>
    UnityHdrp = 1,

    /// <summary>Unreal Engine 5 (Niagara / Material Editor).</summary>
    UnrealEngine5 = 2
}

/// <summary>
/// Целевая платформа исполнения эффекта.
/// </summary>
public enum TargetPlatform
{
    /// <summary>Смартфоны и планшеты (Mobile / AR).</summary>
    MobileAr = 0,

    /// <summary>ПК и игровые консоли (Games).</summary>
    PcConsoleGames = 1,

    /// <summary>VR-шлемы (Standalone / PC VR).</summary>
    VrHeadset = 2
}

/// <summary>
/// Уровень расчётной нагрузки эффекта на целевую платформу.
/// </summary>
public enum LoadLevel
{
    /// <summary>Низкая нагрузка (безопасно для целевой платформы).</summary>
    Low = 0,

    /// <summary>Средняя нагрузка (желательна оптимизация при массовом спавне).</summary>
    Medium = 1,

    /// <summary>Высокая нагрузка (превышение бюджета целевой платформы).</summary>
    High = 2
}

/// <summary>
/// Визуальный стиль 3D-симуляции спецэффекта.
/// </summary>
public enum VfxStyle
{
    /// <summary>Искры и всплеск с гравитацией и отскоком.</summary>
    Sparks = 0,

    /// <summary>Голографические 3D-кольца и сканирование.</summary>
    Hologram = 1,

    /// <summary>Энергетическая воронка / портал.</summary>
    Portal = 2,

    /// <summary>Объёмный туман / восходящие частицы и лучи.</summary>
    Volumetric = 3,

    /// <summary>Кибер-глитч и смещённые 3D-плоскости.</summary>
    Glitch = 4
}

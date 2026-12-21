using VfxManager.Core.Interfaces;
using VfxManager.Core.Models;

namespace VfxManager.Core.Services;

/// <summary>
/// Сервис расчёта нагрузки спецэффекта под целевую платформу (Телефон/AR, Игры PC/Консоли, VR-шлем).
/// </summary>
public class VfxPerformanceEvaluator : IPerformanceEvaluator
{
    /// <summary>
    /// Рассчитывает индекс нагрузки эффекта относительно бюджета целевой платформы.
    /// </summary>
    /// <param name="preset">Анализируемый пресет спецэффекта.</param>
    /// <returns>Отчёт с процентом нагрузки, уровнем и рекомендацией по оптимизации.</returns>
    public PerformanceReport Evaluate(VfxPreset preset)
    {
        ArgumentNullException.ThrowIfNull(preset);

        var (maxBudgetPoints, budgetLabel) = GetPlatformBudget(preset.Platform);
        double engineMultiplier = GetEngineMultiplier(preset.Engine);
        double categoryBaseCost = GetCategoryBaseCost(preset.Category);

        double particleCost = preset.MaxParticles * 0.12;
        double overdrawCost = preset.OverdrawLayers * 18.0;
        double shaderCost = preset.ShaderComplexity * 22.0;
        double durationFactor = preset.DurationSeconds > 10.0 ? 1.12 : 1.0;

        double totalPoints = (categoryBaseCost + particleCost + overdrawCost + shaderCost)
                             * engineMultiplier
                             * durationFactor;

        double loadPercent = Math.Round((totalPoints / maxBudgetPoints) * 100.0, 1);
        LoadLevel level = DetermineLoadLevel(loadPercent);

        return new PerformanceReport
        {
            LoadPercent = loadPercent,
            Level = level,
            IsWithinBudget = loadPercent <= 100.0,
            PlatformBudgetSummary = budgetLabel,
            Recommendation = BuildRecommendation(preset, level, loadPercent)
        };
    }

    /// <summary>
    /// Возвращает расчётный бюджет очков и описание лимитов для выбранной платформы.
    /// </summary>
    /// <param name="platform">Целевая платформа.</param>
    /// <returns>Кортеж из числового бюджета и текстового описания.</returns>
    private static (double BudgetPoints, string Summary) GetPlatformBudget(TargetPlatform platform)
    {
        return platform switch
        {
            TargetPlatform.MobileAr => (180.0, "Телефон (Mobile/AR): жёсткий бюджет (до ~350 частиц, минимум Overdraw)"),
            TargetPlatform.VrHeadset => (280.0, "Шлем (VR): строгий бюджет под 72–90 FPS и стереорендер"),
            TargetPlatform.PcConsoleGames => (750.0, "Игры (PC/Консоли): расширенный GPU-бюджет"),
            _ => (250.0, "Стандартный бюджет")
        };
    }

    /// <summary>
    /// Возвращает поправочный коэффициент стоимости рендеринга для движка.
    /// </summary>
    /// <param name="engine">Игровой движок.</param>
    /// <returns>Множитель нагрузки.</returns>
    private static double GetEngineMultiplier(EngineType engine)
    {
        return engine switch
        {
            EngineType.UnityUrp => 1.0,
            EngineType.UnityHdrp => 1.25,
            EngineType.UnrealEngine5 => 1.20,
            _ => 1.0
        };
    }

    /// <summary>
    /// Возвращает базовую стоимость категории спецэффекта.
    /// </summary>
    /// <param name="category">Категория спецэффекта.</param>
    /// <returns>Базовое число очков нагрузки.</returns>
    private static double GetCategoryBaseCost(VfxCategory category)
    {
        return category switch
        {
            VfxCategory.Particles => 15.0,
            VfxCategory.Shader => 20.0,
            VfxCategory.Lighting => 35.0,
            VfxCategory.PostProcessing => 30.0,
            VfxCategory.Combined => 45.0,
            _ => 15.0
        };
    }

    /// <summary>
    /// Определяет качественный уровень нагрузки по процентному значению.
    /// </summary>
    /// <param name="loadPercent">Рассчитанный процент загрузки бюджета.</param>
    /// <returns>Уровень нагрузки <see cref="LoadLevel"/>.</returns>
    private static LoadLevel DetermineLoadLevel(double loadPercent)
    {
        if (loadPercent <= 65.0)
        {
            return LoadLevel.Low;
        }

        if (loadPercent <= 100.0)
        {
            return LoadLevel.Medium;
        }

        return LoadLevel.High;
    }

    /// <summary>
    /// Формирует понятную практическую рекомендацию для VFX-художника.
    /// </summary>
    /// <param name="preset">Оцениваемый пресет.</param>
    /// <param name="level">Определённый уровень нагрузки.</param>
    /// <param name="loadPercent">Процент использования бюджета.</param>
    /// <returns>Текст рекомендации.</returns>
    private static string BuildRecommendation(VfxPreset preset, LoadLevel level, double loadPercent)
    {
        if (level == LoadLevel.Low)
        {
            return $"Оптимально ({loadPercent}% бюджета). Эффект готов к использованию без дополнительной оптимизации.";
        }

        if (level == LoadLevel.Medium)
        {
            return $"Допустимо ({loadPercent}% бюджета). Ограничьте количество одновременных инстансов в кадре.";
        }

        var hints = new List<string>();
        if (preset.MaxParticles > 500)
        {
            hints.Add("сократите MaxParticles");
        }

        if (preset.OverdrawLayers > 4)
        {
            hints.Add("уменьшите слои прозрачности (Overdraw)");
        }

        if (preset.ShaderComplexity >= 4)
        {
            hints.Add("упростите шейдер или запеките шум в текстуру");
        }

        if (preset.Platform == TargetPlatform.MobileAr && preset.Engine == EngineType.UnityHdrp)
        {
            hints.Add("переведите эффект с HDRP на URP для мобильных устройств");
        }

        string advice = hints.Count > 0 ? string.Join("; ", hints) : "разбейте эффект на LOD-уровни";
        return $"Превышение бюджета ({loadPercent}%). Рекомендация: {advice}.";
    }
}

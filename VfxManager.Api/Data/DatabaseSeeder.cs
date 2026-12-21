using VfxManager.Core.Models;

namespace VfxManager.Api.Data;

/// <summary>
/// Начальное наполнение базы данных реалистичными пресетами VFX для Unity и Unreal Engine.
/// </summary>
public static class DatabaseSeeder
{
    /// <summary>
    /// Создаёт базу данных при необходимости и заполняет её стартовыми пресетами, если таблица пуста.
    /// </summary>
    /// <param name="context">Контекст базы данных SQLite.</param>
    public static void EnsureSeeded(VfxDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.Database.EnsureCreated();

        try
        {
            if (context.Presets.Any())
            {
                return;
            }
        }
        catch
        {
            context.Database.EnsureDeleted();
            context.Database.EnsureCreated();
        }

        var now = DateTime.UtcNow;
        var initialPresets = new List<VfxPreset>
        {
            new()
            {
                Name = "AR-маркер: голографический контур",
                Category = VfxCategory.Shader,
                Engine = EngineType.UnityUrp,
                Platform = TargetPlatform.MobileAr,
                MaxParticles = 40,
                DurationSeconds = 4.0,
                OverdrawLayers = 2,
                ShaderComplexity = 2,
                PrimaryColorHex = "#00EEFF",
                VisualStyle = VfxStyle.Hologram,
                Tags = "AR, голограмма, мобильный, URP",
                Notes = "Fresnel + сканлайны в Shader Graph без тяжёлых текстурных выборок. Стабильные 60 FPS на смартфонах.",
                UpdatedAtUtc = now.AddMinutes(-40)
            },
            new()
            {
                Name = "Искры от сварки (VR-тренажёр)",
                Category = VfxCategory.Particles,
                Engine = EngineType.UnityUrp,
                Platform = TargetPlatform.VrHeadset,
                MaxParticles = 320,
                DurationSeconds = 2.5,
                OverdrawLayers = 2,
                ShaderComplexity = 2,
                PrimaryColorHex = "#FFB800",
                VisualStyle = VfxStyle.Sparks,
                Tags = "VR, искры, тренажёр, коллизии",
                Notes = "Растянутые билборды с упрощённой коллизией по плоскостям. Подходит для автономных VR-шлемов.",
                UpdatedAtUtc = now.AddMinutes(-35)
            },
            new()
            {
                Name = "Пространственный портал (VR)",
                Category = VfxCategory.Combined,
                Engine = EngineType.UnrealEngine5,
                Platform = TargetPlatform.VrHeadset,
                MaxParticles = 650,
                DurationSeconds = 12.0,
                OverdrawLayers = 5,
                ShaderComplexity = 4,
                PrimaryColorHex = "#FF2E88",
                VisualStyle = VfxStyle.Portal,
                Tags = "VR, Niagara, портал, искажение",
                Notes = "Спираль частиц Niagara + материал с UV-искажением. На автономном шлеме требуется LOD по дистанции.",
                UpdatedAtUtc = now.AddMinutes(-30)
            },
            new()
            {
                Name = "Ударная волна и обломки (PC)",
                Category = VfxCategory.Combined,
                Engine = EngineType.UnrealEngine5,
                Platform = TargetPlatform.PcConsoleGames,
                MaxParticles = 2400,
                DurationSeconds = 3.2,
                OverdrawLayers = 6,
                ShaderComplexity = 4,
                PrimaryColorHex = "#FF5722",
                VisualStyle = VfxStyle.Sparks,
                Tags = "UE5, Niagara, взрыв, игры",
                Notes = "GPU-симуляция частиц с динамическим освещением и дисторшном. Рассчитано на ПК и консоли.",
                UpdatedAtUtc = now.AddMinutes(-25)
            },
            new()
            {
                Name = "Объёмный туман арены",
                Category = VfxCategory.Lighting,
                Engine = EngineType.UnityHdrp,
                Platform = TargetPlatform.PcConsoleGames,
                MaxParticles = 180,
                DurationSeconds = 20.0,
                OverdrawLayers = 4,
                ShaderComplexity = 4,
                PrimaryColorHex = "#7CE8FF",
                VisualStyle = VfxStyle.Volumetric,
                Tags = "HDRP, туман, свет, атмосфера",
                Notes = "Local Volumetric Fog + медленный дрейф пыли. Хорошо держит кадр на десктопных видеокартах.",
                UpdatedAtUtc = now.AddMinutes(-20)
            },
            new()
            {
                Name = "Вспышка подбора предмета (AR)",
                Category = VfxCategory.Particles,
                Engine = EngineType.UnrealEngine5,
                Platform = TargetPlatform.MobileAr,
                MaxParticles = 90,
                DurationSeconds = 1.2,
                OverdrawLayers = 2,
                ShaderComplexity = 1,
                PrimaryColorHex = "#B8FF00",
                VisualStyle = VfxStyle.Sparks,
                Tags = "Mobile, AR, лут, быстрый",
                Notes = "Короткий всплеск с запечённым спрайт-листом. Минимальный расход батареи и памяти.",
                UpdatedAtUtc = now.AddMinutes(-15)
            },
            new()
            {
                Name = "Кибер-глитч экрана (Постобработка)",
                Category = VfxCategory.PostProcessing,
                Engine = EngineType.UnityUrp,
                Platform = TargetPlatform.PcConsoleGames,
                MaxParticles = 0,
                DurationSeconds = 0.8,
                OverdrawLayers = 1,
                ShaderComplexity = 3,
                PrimaryColorHex = "#FF2E88",
                VisualStyle = VfxStyle.Glitch,
                Tags = "постобработка, глитч, URP, экран",
                Notes = "Full-Screen Pass Renderer Feature с хроматическим сдвигом и сканлайнами.",
                UpdatedAtUtc = now.AddMinutes(-10)
            }
        };

        context.Presets.AddRange(initialPresets);
        context.SaveChanges();
    }
}

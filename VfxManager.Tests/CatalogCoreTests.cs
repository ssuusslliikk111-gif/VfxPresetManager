using VfxManager.Core.Interfaces;
using VfxManager.Core.Models;
using VfxManager.Core.Patterns;
using VfxManager.Core.Services;
using Xunit;

namespace VfxManager.Tests;

/// <summary>
/// Потокобезопасная заглушка репозитория в памяти для модульного тестирования фасада.
/// </summary>
internal sealed class InMemoryPresetRepository : IPresetRepository
{
    private readonly List<VfxPreset> _items = new();
    private int _nextId = 1;

    /// <inheritdoc />
    public Task<List<VfxPreset>> GetAllAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(_items.Select(p => p.Clone()).ToList());

    /// <inheritdoc />
    public Task<VfxPreset?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => Task.FromResult(_items.FirstOrDefault(p => p.Id == id)?.Clone());

    /// <inheritdoc />
    public Task<VfxPreset> AddAsync(VfxPreset preset, CancellationToken cancellationToken = default)
    {
        var copy = preset.Clone();
        copy.Id = _nextId++;
        _items.Add(copy);
        return Task.FromResult(copy.Clone());
    }

    /// <inheritdoc />
    public Task<bool> UpdateAsync(VfxPreset preset, CancellationToken cancellationToken = default)
    {
        int index = _items.FindIndex(p => p.Id == preset.Id);
        if (index < 0)
        {
            return Task.FromResult(false);
        }

        _items[index] = preset.Clone();
        return Task.FromResult(true);
    }

    /// <inheritdoc />
    public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        int removed = _items.RemoveAll(p => p.Id == id);
        return Task.FromResult(removed > 0);
    }

    /// <inheritdoc />
    public Task ReplaceAllAsync(IEnumerable<VfxPreset> presets, CancellationToken cancellationToken = default)
    {
        _items.Clear();
        _items.AddRange(presets.Select(p => p.Clone()));
        return Task.CompletedTask;
    }
}

/// <summary>
/// Модульные тесты (xUnit) для валидатора, калькулятора нагрузки и паттернов «Фасад» и «Хранитель».
/// </summary>
public class CatalogCoreTests
{
    private readonly VfxPresetValidator _validator = new();
    private readonly VfxPerformanceEvaluator _evaluator = new();

    /// <summary>
    /// Проверяет, что корректно заполненный пресет успешно проходит валидацию.
    /// </summary>
    [Fact]
    public void Validator_ValidPreset_ReturnsIsValidTrue()
    {
        var preset = new VfxPreset
        {
            Name = "Искры сварки VR",
            Category = VfxCategory.Particles,
            Engine = EngineType.UnityUrp,
            Platform = TargetPlatform.VrHeadset,
            MaxParticles = 250,
            DurationSeconds = 2.0,
            OverdrawLayers = 2,
            ShaderComplexity = 2
        };

        var result = _validator.Validate(preset);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    /// <summary>
    /// Проверяет, что некорректные параметры (пустое имя, отрицательные частицы, нулевая длительность) отклоняются.
    /// </summary>
    [Fact]
    public void Validator_InvalidFields_ReturnsValidationErrors()
    {
        var preset = new VfxPreset
        {
            Name = "",
            MaxParticles = -10,
            DurationSeconds = 0,
            OverdrawLayers = 50,
            ShaderComplexity = 9
        };

        var result = _validator.Validate(preset);

        Assert.False(result.IsValid);
        Assert.True(result.Errors.Count >= 4);
    }

    /// <summary>
    /// Проверяет, что один и тот же тяжёлый эффект даёт перегрузку на Телефоне (AR), но укладывается в бюджет PC-игр.
    /// </summary>
    [Fact]
    public void Evaluator_HeavyEffect_OverloadsMobileArButFitsPcGames()
    {
        var mobilePreset = new VfxPreset
        {
            Name = "Взрыв Niagara",
            Category = VfxCategory.Combined,
            Engine = EngineType.UnrealEngine5,
            Platform = TargetPlatform.MobileAr,
            MaxParticles = 1500,
            DurationSeconds = 3.0,
            OverdrawLayers = 5,
            ShaderComplexity = 4
        };

        var pcPreset = mobilePreset.Clone();
        pcPreset.Platform = TargetPlatform.PcConsoleGames;

        var mobileReport = _evaluator.Evaluate(mobilePreset);
        var pcReport = _evaluator.Evaluate(pcPreset);

        Assert.Equal(LoadLevel.High, mobileReport.Level);
        Assert.False(mobileReport.IsWithinBudget);
        Assert.True(pcReport.IsWithinBudget);
        Assert.True(mobileReport.LoadPercent > pcReport.LoadPercent);
    }

    /// <summary>
    /// Проверяет работу паттернов «Фасад» и «Хранитель»: создание, удаление и успешный откат (Undo).
    /// </summary>
    [Fact]
    public async Task FacadeAndMemento_DeleteAndUndo_RestoresDeletedPreset()
    {
        var repo = new InMemoryPresetRepository();
        var history = new CatalogHistory();
        var facade = new VfxCatalogFacade(repo, _validator, _evaluator, history);

        var created = await facade.CreatePresetAsync(new VfxPreset
        {
            Name = "Портал VR",
            Category = VfxCategory.Combined,
            Engine = EngineType.UnrealEngine5,
            Platform = TargetPlatform.VrHeadset,
            MaxParticles = 400,
            DurationSeconds = 5.0,
            OverdrawLayers = 3,
            ShaderComplexity = 3
        });

        Assert.True(created.IsSuccess);
        int id = created.Data!.Id;

        var deleted = await facade.DeletePresetAsync(id);
        Assert.True(deleted.IsSuccess);
        Assert.Empty(await facade.GetPresetsAsync());
        Assert.True(facade.CanUndo);

        var undo = await facade.UndoLastChangeAsync();
        Assert.True(undo.IsSuccess);

        var restoredList = await facade.GetPresetsAsync();
        Assert.Single(restoredList);
        Assert.Equal("Портал VR", restoredList[0].Name);
    }

    /// <summary>
    /// Проверяет фильтрацию пресетов по движку и платформе через фасад.
    /// </summary>
    [Fact]
    public async Task Facade_FilterByEngineAndPlatform_ReturnsMatchingPresetsOnly()
    {
        var repo = new InMemoryPresetRepository();
        var facade = new VfxCatalogFacade(repo, _validator, _evaluator, new CatalogHistory());

        await facade.CreatePresetAsync(new VfxPreset
        {
            Name = "AR Голограмма",
            Engine = EngineType.UnityUrp,
            Platform = TargetPlatform.MobileAr,
            MaxParticles = 50,
            DurationSeconds = 2.0,
            OverdrawLayers = 1,
            ShaderComplexity = 2
        });

        await facade.CreatePresetAsync(new VfxPreset
        {
            Name = "UE5 Взрыв",
            Engine = EngineType.UnrealEngine5,
            Platform = TargetPlatform.PcConsoleGames,
            MaxParticles = 1200,
            DurationSeconds = 3.0,
            OverdrawLayers = 4,
            ShaderComplexity = 4
        });

        var filtered = await facade.GetPresetsAsync(new PresetFilter
        {
            Engine = EngineType.UnrealEngine5,
            Platform = TargetPlatform.PcConsoleGames
        });

        Assert.Single(filtered);
        Assert.Equal("UE5 Взрыв", filtered[0].Name);
    }

    /// <summary>
    /// Проверяет генерацию C#-кода для Unity и HLSL-кода для Unreal Engine 5.
    /// </summary>
    [Fact]
    public void CodeGenerator_GeneratesUnityCSharpAndUnrealHlsl()
    {
        var generator = new VfxCodeGenerator();

        var unityPreset = new VfxPreset
        {
            Name = "Искры сварки",
            Engine = EngineType.UnityUrp,
            Platform = TargetPlatform.VrHeadset,
            MaxParticles = 300,
            DurationSeconds = 2.0,
            OverdrawLayers = 2,
            ShaderComplexity = 2
        };

        var unrealPreset = unityPreset.Clone();
        unrealPreset.Engine = EngineType.UnrealEngine5;

        var (unityFile, unityCode) = generator.Generate(unityPreset);
        var (ueFile, ueCode) = generator.Generate(unrealPreset);

        Assert.EndsWith(".cs", unityFile);
        Assert.Contains("ParticleSystem", unityCode);
        Assert.Contains("new Color(0.722f, 1.000f, 0.000f, 1f)", unityCode);
        Assert.EndsWith(".hlsl", ueFile);
        Assert.Contains("Niagara", ueCode);
        Assert.Contains("float3(0.722, 1.000, 0.000)", ueCode);

        var importedUnity = generator.TryImportFromCode(unityFile, unityCode);
        Assert.NotNull(importedUnity);
        Assert.Equal(300, importedUnity!.MaxParticles);
        Assert.Equal(EngineType.UnityUrp, importedUnity.Engine);

        var importedUe = generator.TryImportFromCode(ueFile, ueCode);
        Assert.NotNull(importedUe);
        Assert.Equal(EngineType.UnrealEngine5, importedUe!.Engine);
    }

    /// <summary>
    /// Проверяет парсинг реального YAML-файла Unity .prefab с ParticleSystem.
    /// </summary>
    [Fact]
    public void CodeGenerator_ParsesUnityPrefabYaml_ExtractsParticlesAndDuration()
    {
        var generator = new VfxCodeGenerator();
        string samplePrefab = """
            %YAML 1.1
            %TAG !u! tag:unity3d.com,2011:
            --- !u!198 &19800001
            ParticleSystem:
              lengthInSec: 4.5
              InitialModule:
                maxNumParticles: 750
            """;

        var parsed = generator.TryImportFromCode("FireExplosion.prefab", samplePrefab);

        Assert.NotNull(parsed);
        Assert.Equal("FireExplosion", parsed!.Name);
        Assert.Equal(750, parsed.MaxParticles);
        Assert.Equal(4.5, parsed.DurationSeconds);
        Assert.Equal(EngineType.UnityUrp, parsed.Engine);
    }
}

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using VfxManager.Core.Models;

namespace VfxManager.Core.Services;

/// <summary>
/// Контракт генератора и парсера кода спецэффектов для Unity (C#) и Unreal Engine 5 (HLSL / Niagara).
/// </summary>
public interface IVfxCodeGenerator
{
    /// <summary>
    /// Генерирует исходный код спецэффекта под выбранный движок пресета.
    /// </summary>
    /// <param name="preset">Пресет спецэффекта.</param>
    /// <returns>Кортеж с рекомендуемым именем файла и сгенерированным кодом.</returns>
    (string FileName, string SourceCode) Generate(VfxPreset preset);

    /// <summary>
    /// Импортирует параметры пресета из ранее сгенерированного файла Unity (.cs) или Unreal Engine 5 (.hlsl).
    /// </summary>
    /// <param name="fileName">Имя импортируемого файла.</param>
    /// <param name="sourceCode">Текстовое содержимое файла.</param>
    /// <returns>Восстановленный объект <see cref="VfxPreset"/> либо null, если формат не распознан.</returns>
    VfxPreset? TryImportFromCode(string fileName, string sourceCode);
}

/// <summary>
/// Генератор и импортёр готовых C#-скриптов Unity (URP/HDRP) и HLSL/Niagara-файлов для Unreal Engine 5.
/// </summary>
public class VfxCodeGenerator : IVfxCodeGenerator
{
    /// <inheritdoc />
    public (string FileName, string SourceCode) Generate(VfxPreset preset)
    {
        ArgumentNullException.ThrowIfNull(preset);
        string safeIdentifier = BuildSafeIdentifier(preset.Name);

        return preset.Engine == EngineType.UnrealEngine5
            ? ($"{safeIdentifier}_Niagara.hlsl", GenerateUnrealHlsl(preset, safeIdentifier))
            : ($"{safeIdentifier}Vfx.cs", GenerateUnityCSharp(preset, safeIdentifier));
    }

    /// <inheritdoc />
    public VfxPreset? TryImportFromCode(string fileName, string sourceCode)
    {
        if (string.IsNullOrWhiteSpace(sourceCode))
        {
            return null;
        }

        if (fileName.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)
            || sourceCode.Contains("ParticleSystem:", StringComparison.OrdinalIgnoreCase))
        {
            return ParseUnityPrefabYaml(fileName, sourceCode);
        }

        bool isUnreal = fileName.EndsWith(".hlsl", StringComparison.OrdinalIgnoreCase)
                        || sourceCode.Contains("Unreal Engine 5", StringComparison.OrdinalIgnoreCase);

        string name = ExtractMatch(sourceCode, @"//\s*Эффект:\s*([^\r\n|]+)")?.Trim()
                      ?? Path.GetFileNameWithoutExtension(fileName);

        int maxParticles = ParseInt(
            ExtractMatch(sourceCode, @"maxParticles\s*=\s*(\d+)")
            ?? ExtractMatch(sourceCode, @"_MAX_PARTICLES\s+(\d+)"), 250);

        double duration = ParseDouble(
            ExtractMatch(sourceCode, @"durationSeconds\s*=\s*([0-9.]+)f?")
            ?? ExtractMatch(sourceCode, @"_DURATION\s+([0-9.]+)f?"), 2.5);

        int overdraw = ParseInt(
            ExtractMatch(sourceCode, @"overdrawLayers\s*=\s*(\d+)")
            ?? ExtractMatch(sourceCode, @"_OVERDRAW_LAYERS\s+(\d+)"), 2);

        int shader = ParseInt(
            ExtractMatch(sourceCode, @"shaderComplexity\s*=\s*(\d+)")
            ?? ExtractMatch(sourceCode, @"_SHADER_TIER\s+(\d+)"), 2);

        string hexColor = ExtractMatch(sourceCode, @"ColorHex:\s*(#[0-9A-Fa-f]{6})") ?? "#B8FF00";

        EngineType engine = isUnreal
            ? EngineType.UnrealEngine5
            : (sourceCode.Contains("HDRP", StringComparison.OrdinalIgnoreCase) ? EngineType.UnityHdrp : EngineType.UnityUrp);

        TargetPlatform platform = TargetPlatform.VrHeadset;
        if (sourceCode.Contains("Mobile", StringComparison.OrdinalIgnoreCase))
        {
            platform = TargetPlatform.MobileAr;
        }
        else if (sourceCode.Contains("PcConsoleGames", StringComparison.OrdinalIgnoreCase) || sourceCode.Contains("PC / Console", StringComparison.OrdinalIgnoreCase))
        {
            platform = TargetPlatform.PcConsoleGames;
        }

        VfxStyle style = VfxStyle.Sparks;
        string? styleText = ExtractMatch(sourceCode, @"Style:\s*(\w+)");
        if (!string.IsNullOrWhiteSpace(styleText) && Enum.TryParse<VfxStyle>(styleText, true, out var parsedStyle))
        {
            style = parsedStyle;
        }

        return new VfxPreset
        {
            Name = name,
            Engine = engine,
            Platform = platform,
            Category = style switch
            {
                VfxStyle.Hologram => VfxCategory.Shader,
                VfxStyle.Volumetric => VfxCategory.Lighting,
                VfxStyle.Glitch => VfxCategory.PostProcessing,
                VfxStyle.Portal => VfxCategory.Combined,
                _ => VfxCategory.Particles
            },
            VisualStyle = style,
            PrimaryColorHex = hexColor,
            MaxParticles = Math.Clamp(maxParticles, 0, 500_000),
            DurationSeconds = Math.Clamp(duration, 0.1, 300),
            OverdrawLayers = Math.Clamp(overdraw, 0, 32),
            ShaderComplexity = Math.Clamp(shader, 1, 5),
            Tags = isUnreal ? "UE5, Niagara, импорт" : "Unity, C#, импорт",
            Notes = $"Импортировано из файла {fileName}."
        };
    }

    /// <summary>
    /// Генерирует готовый C#-компонент MonoBehaviour для настройки ParticleSystem в Unity URP/HDRP.
    /// </summary>
    /// <param name="preset">Параметры спецэффекта.</param>
    /// <param name="className">Безопасное имя класса C#.</param>
    /// <returns>Исходный код C# для Unity.</returns>
    private static string GenerateUnityCSharp(VfxPreset preset, string className)
    {
        string duration = preset.DurationSeconds.ToString("0.##", CultureInfo.InvariantCulture);
        string pipeline = preset.Engine == EngineType.UnityHdrp ? "HDRP" : "URP";
        var (r, g, b) = ParseHexToFloatRgb(preset.PrimaryColorHex);
        string rStr = r.ToString("0.000", CultureInfo.InvariantCulture);
        string gStr = g.ToString("0.000", CultureInfo.InvariantCulture);
        string bStr = b.ToString("0.000", CultureInfo.InvariantCulture);
        int emissionRate = Math.Max(5, (int)Math.Round(preset.MaxParticles / Math.Max(0.25, preset.DurationSeconds)));

        var sb = new StringBuilder();
        sb.AppendLine("// Сгенерировано в VFX Preset Manager");
        sb.AppendLine($"// Эффект: {preset.Name}");
        sb.AppendLine($"// Пайплайн: Unity {pipeline} | Платформа: {preset.Platform} | Style: {preset.VisualStyle} | ColorHex: {preset.PrimaryColorHex}");
        sb.AppendLine("using UnityEngine;");
        sb.AppendLine("using UnityEngine.Rendering;");
        sb.AppendLine();
        sb.AppendLine("[ExecuteAlways]");
        sb.AppendLine("[RequireComponent(typeof(ParticleSystem))]");
        sb.AppendLine($"public class {className}Vfx : MonoBehaviour");
        sb.AppendLine("{");
        sb.AppendLine($"    [Header(\"Параметры пресета ({preset.Category})\")]");
        sb.AppendLine($"    public int maxParticles = {preset.MaxParticles};");
        sb.AppendLine($"    public float durationSeconds = {duration}f;");
        sb.AppendLine($"    public int overdrawLayers = {preset.OverdrawLayers};");
        sb.AppendLine($"    [Range(1, 5)] public int shaderComplexity = {preset.ShaderComplexity};");
        sb.AppendLine($"    public Color primaryColor = new Color({rStr}f, {gStr}f, {bStr}f, 1f);");
        sb.AppendLine();
        sb.AppendLine("    private ParticleSystem _ps;");
        sb.AppendLine();
        sb.AppendLine("    private void OnEnable()");
        sb.AppendLine("    {");
        sb.AppendLine("        _ps = GetComponent<ParticleSystem>();");
        sb.AppendLine("        ApplyPreset();");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine("    /// <summary>Применяет параметры пресета к системе частиц Unity.</summary>");
        sb.AppendLine("    public void ApplyPreset()");
        sb.AppendLine("    {");
        sb.AppendLine("        var main = _ps.main;");
        sb.AppendLine("        main.duration = durationSeconds;");
        sb.AppendLine("        main.maxParticles = maxParticles;");
        sb.AppendLine("        main.startColor = primaryColor;");
        sb.AppendLine("        main.startLifetime = Mathf.Max(0.2f, durationSeconds * 0.65f);");
        sb.AppendLine($"        main.startSpeed = {(preset.VisualStyle == VfxStyle.Sparks ? "6.5f" : "2.2f")};");
        sb.AppendLine();
        sb.AppendLine("        var emission = _ps.emission;");
        sb.AppendLine($"        emission.rateOverTime = {emissionRate}f;");
        sb.AppendLine();
        sb.AppendLine($"        var renderer = _ps.GetComponent<ParticleSystemRenderer>();");
        sb.AppendLine($"        Texture2D maskTex = Resources.Load<Texture2D>(\"VfxPresets/{className}_Mask\");");
        sb.AppendLine("        if (maskTex != null)");
        sb.AppendLine("        {");
        sb.AppendLine("            Shader shader = Shader.Find(\"Universal Render Pipeline/Particles/Unlit\") ?? Shader.Find(\"Particles/Standard Unlit\") ?? Shader.Find(\"Sprites/Default\");");
        sb.AppendLine("            if (shader != null)");
        sb.AppendLine("            {");
        sb.AppendLine("                Material mat = new Material(shader);");
        sb.AppendLine("                mat.mainTexture = maskTex;");
        sb.AppendLine("                if (mat.HasProperty(\"_BaseMap\")) mat.SetTexture(\"_BaseMap\", maskTex);");
        sb.AppendLine("                if (mat.HasProperty(\"_Surface\")) mat.SetFloat(\"_Surface\", 1f);");
        sb.AppendLine("                if (mat.HasProperty(\"_Blend\")) mat.SetFloat(\"_Blend\", 2f);");
        sb.AppendLine("                if (mat.HasProperty(\"_SrcBlend\")) mat.SetInt(\"_SrcBlend\", (int)BlendMode.SrcAlpha);");
        sb.AppendLine("                if (mat.HasProperty(\"_DstBlend\")) mat.SetInt(\"_DstBlend\", (int)BlendMode.One);");
        sb.AppendLine("                if (mat.HasProperty(\"_ZWrite\")) mat.SetInt(\"_ZWrite\", 0);");
        sb.AppendLine("                mat.EnableKeyword(\"_SURFACE_TYPE_TRANSPARENT\");");
        sb.AppendLine("                mat.renderQueue = (int)RenderQueue.Transparent;");
        sb.AppendLine("                renderer.sharedMaterial = mat;");
        sb.AppendLine("            }");
        sb.AppendLine("        }");
        if (preset.Platform is TargetPlatform.MobileAr or TargetPlatform.VrHeadset)
        {
            sb.AppendLine("        // Оптимизация под мобильные устройства и VR-шлемы");
            sb.AppendLine("        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;");
            sb.AppendLine("        renderer.receiveShadows = false;");
        }
        else
        {
            sb.AppendLine("        renderer.enableGPUInstancing = true;");
        }

        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    /// <summary>
    /// Генерирует HLSL-сниппет Custom Node / Niagara-параметры для Unreal Engine 5.
    /// </summary>
    /// <param name="preset">Параметры спецэффекта.</param>
    /// <param name="effectId">Безопасный идентификатор эффекта.</param>
    /// <returns>Исходный код HLSL для Unreal Engine 5.</returns>
    private static string GenerateUnrealHlsl(VfxPreset preset, string effectId)
    {
        string duration = preset.DurationSeconds.ToString("0.##", CultureInfo.InvariantCulture);
        string spawnRate = Math.Max(5, (int)Math.Round(preset.MaxParticles / Math.Max(0.25, preset.DurationSeconds))).ToString(CultureInfo.InvariantCulture);
        var (r, g, b) = ParseHexToFloatRgb(preset.PrimaryColorHex);
        string rStr = r.ToString("0.000", CultureInfo.InvariantCulture);
        string gStr = g.ToString("0.000", CultureInfo.InvariantCulture);
        string bStr = b.ToString("0.000", CultureInfo.InvariantCulture);

        var sb = new StringBuilder();
        sb.AppendLine("// Сгенерировано в VFX Preset Manager для Unreal Engine 5 (Niagara / Material Editor)");
        sb.AppendLine($"// Эффект: {preset.Name}");
        sb.AppendLine($"// Категория: {preset.Category} | Платформа: {preset.Platform} | Style: {preset.VisualStyle} | ColorHex: {preset.PrimaryColorHex}");
        sb.AppendLine();
        sb.AppendLine($"#define VFX_{effectId.ToUpperInvariant()}_MAX_PARTICLES {preset.MaxParticles}");
        sb.AppendLine($"#define VFX_{effectId.ToUpperInvariant()}_DURATION {duration}f");
        sb.AppendLine($"#define VFX_{effectId.ToUpperInvariant()}_OVERDRAW_LAYERS {preset.OverdrawLayers}");
        sb.AppendLine($"#define VFX_{effectId.ToUpperInvariant()}_SHADER_TIER {preset.ShaderComplexity}");
        sb.AppendLine();
        sb.AppendLine("// Параметры Niagara Emitter:");
        sb.AppendLine($"//   SpawnRate = {spawnRate};");
        sb.AppendLine($"//   SimTarget = {(preset.Platform == TargetPlatform.PcConsoleGames ? "GPUComputeSim" : "CPUSim")};");
        sb.AppendLine($"//   PrimaryColor = LinearColor({rStr}, {gStr}, {bStr}, 1.0);");
        sb.AppendLine();
        sb.AppendLine("// HLSL Custom Material Node (UV, Time, Intensity)");
        sb.AppendLine("float2 centered = UV - float2(0.5, 0.5);");
        sb.AppendLine("float dist = length(centered);");
        sb.AppendLine($"float pulse = 0.5 + 0.5 * sin(Time * {(1.5 + preset.ShaderComplexity * 0.8).ToString("0.0", CultureInfo.InvariantCulture)} - dist * 12.0);");
        sb.AppendLine($"float mask = saturate(1.0 - dist * 2.0) * pow(pulse, {Math.Max(1, preset.OverdrawLayers)});");
        sb.AppendLine($"return float3({rStr}, {gStr}, {bStr}) * mask * Intensity;");
        return sb.ToString();
    }

    /// <summary>
    /// Извлекает реальные параметры ParticleSystem из текстового файла Unity .prefab (YAML).
    /// </summary>
    /// <param name="fileName">Имя файла .prefab.</param>
    /// <param name="yamlContent">Текстовое содержимое YAML.</param>
    /// <returns>Заполненный пресет спецэффекта.</returns>
    private static VfxPreset ParseUnityPrefabYaml(string fileName, string yamlContent)
    {
        string baseName = Path.GetFileNameWithoutExtension(fileName);
        int maxParticles = ParseInt(ExtractMatch(yamlContent, @"maxNumParticles:\s*(\d+)"), 500);
        double duration = ParseDouble(ExtractMatch(yamlContent, @"lengthInSec:\s*([0-9.]+)"), 3.0);

        string colorHex = "#FFB800";
        var colorMatch = Regex.Match(yamlContent, @"minMaxState:[\s\S]{0,200}?maxColor:\s*\{r:\s*([0-9.]+),\s*g:\s*([0-9.]+),\s*b:\s*([0-9.]+)");
        if (colorMatch.Success)
        {
            byte r = (byte)Math.Clamp(ParseDouble(colorMatch.Groups[1].Value, 1.0) * 255, 0, 255);
            byte g = (byte)Math.Clamp(ParseDouble(colorMatch.Groups[2].Value, 0.7) * 255, 0, 255);
            byte b = (byte)Math.Clamp(ParseDouble(colorMatch.Groups[3].Value, 0.0) * 255, 0, 255);
            colorHex = $"#{r:X2}{g:X2}{b:X2}";
        }

        return new VfxPreset
        {
            Name = baseName,
            Category = VfxCategory.Particles,
            Engine = EngineType.UnityUrp,
            Platform = TargetPlatform.VrHeadset,
            VisualStyle = VfxStyle.Sparks,
            PrimaryColorHex = colorHex,
            MaxParticles = Math.Clamp(maxParticles, 0, 500_000),
            DurationSeconds = Math.Clamp(duration, 0.1, 300),
            OverdrawLayers = 3,
            ShaderComplexity = 2,
            Tags = "Unity, prefab, автоимпорт",
            Notes = $"Импортировано из Unity Prefab ({fileName}). Параметры maxNumParticles и lengthInSec прочитаны из YAML."
        };
    }

    /// <summary>
    /// Преобразует HEX-цвет в нормализованные каналы RGB [0..1].
    /// </summary>
    /// <param name="hex">Цвет в формате #RRGGBB.</param>
    /// <returns>Кортеж (R, G, B) в диапазоне 0..1.</returns>
    private static (double R, double G, double B) ParseHexToFloatRgb(string hex)
    {
        if (string.IsNullOrWhiteSpace(hex) || hex.Length != 7 || hex[0] != '#')
        {
            return (0.72, 1.0, 0.0);
        }

        if (byte.TryParse(hex.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte r) &&
            byte.TryParse(hex.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte g) &&
            byte.TryParse(hex.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b))
        {
            return (r / 255.0, g / 255.0, b / 255.0);
        }

        return (0.72, 1.0, 0.0);
    }

    /// <summary>
    /// Извлекает первую группу совпадения регулярного выражения.
    /// </summary>
    /// <param name="input">Исходный текст.</param>
    /// <param name="pattern">Шаблон регулярного выражения.</param>
    /// <returns>Найденная подстрока либо null.</returns>
    private static string? ExtractMatch(string input, string pattern)
    {
        var match = Regex.Match(input, pattern, RegexOptions.IgnoreCase);
        return match.Success && match.Groups.Count > 1 ? match.Groups[1].Value : null;
    }

    /// <summary>
    /// Безопасно парсит целое число со значением по умолчанию.
    /// </summary>
    /// <param name="raw">Строковое представление.</param>
    /// <param name="fallback">Значение по умолчанию.</param>
    /// <returns>Распознанное целое число.</returns>
    private static int ParseInt(string? raw, int fallback) =>
        int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;

    /// <summary>
    /// Безопасно парсит вещественное число со значением по умолчанию.
    /// </summary>
    /// <param name="raw">Строковое представление.</param>
    /// <param name="fallback">Значение по умолчанию.</param>
    /// <returns>Распознанное число с плавающей точкой.</returns>
    private static double ParseDouble(string? raw, double fallback) =>
        double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fallback;

    /// <summary>
    /// Преобразует произвольное название пресета в безопасный латинский идентификатор.
    /// </summary>
    /// <param name="rawName">Исходное название спецэффекта.</param>
    /// <returns>Идентификатор без пробелов и спецсимволов.</returns>
    private static string BuildSafeIdentifier(string rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName))
        {
            return "CustomEffect";
        }

        var map = new Dictionary<char, string>
        {
            ['а'] = "a", ['б'] = "b", ['в'] = "v", ['г'] = "g", ['д'] = "d", ['е'] = "e", ['ё'] = "e",
            ['ж'] = "zh", ['з'] = "z", ['и'] = "i", ['й'] = "y", ['к'] = "k", ['л'] = "l", ['м'] = "m",
            ['н'] = "n", ['о'] = "o", ['п'] = "p", ['р'] = "r", ['с'] = "s", ['т'] = "t", ['у'] = "u",
            ['ф'] = "f", ['х'] = "h", ['ц'] = "ts", ['ч'] = "ch", ['ш'] = "sh", ['щ'] = "sch",
            ['ъ'] = "", ['ы'] = "y", ['ь'] = "", ['э'] = "e", ['ю'] = "yu", ['я'] = "ya"
        };

        var sb = new StringBuilder();
        bool upperNext = true;
        foreach (char ch in rawName.ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(ch))
            {
                sb.Append(upperNext ? char.ToUpperInvariant(ch) : ch);
                upperNext = false;
            }
            else if (map.TryGetValue(ch, out string? latin) && latin.Length > 0)
            {
                sb.Append(upperNext ? char.ToUpperInvariant(latin[0]) + latin[1..] : latin);
                upperNext = false;
            }
            else
            {
                upperNext = true;
            }
        }

        string id = sb.ToString();
        if (string.IsNullOrEmpty(id) || char.IsDigit(id[0]))
        {
            return "Vfx" + id;
        }

        return id.Length > 32 ? id[..32] : id;
    }
}

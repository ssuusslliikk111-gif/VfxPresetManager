using VfxManager.Core.Interfaces;
using VfxManager.Core.Models;

namespace VfxManager.Core.Services;

/// <summary>
/// Сервис валидации входных параметров пресета спецэффекта.
/// </summary>
public class VfxPresetValidator : IPresetValidator
{
    /// <summary>
    /// Выполняет проверку всех обязательных полей и допустимых диапазонов значений пресета.
    /// </summary>
    /// <param name="preset">Проверяемый пресет.</param>
    /// <returns>Результат валидации со списком найденных ошибок.</returns>
    public ValidationResult Validate(VfxPreset preset)
    {
        var result = new ValidationResult();
        if (preset is null)
        {
            result.Errors.Add("Пресет не может быть пустым.");
            return result;
        }

        if (string.IsNullOrWhiteSpace(preset.Name))
        {
            result.Errors.Add("Укажите название спецэффекта.");
        }
        else if (preset.Name.Trim().Length < 2 || preset.Name.Trim().Length > 100)
        {
            result.Errors.Add("Название должно содержать от 2 до 100 символов.");
        }

        if (preset.MaxParticles < 0 || preset.MaxParticles > 500_000)
        {
            result.Errors.Add("Количество частиц должно быть в диапазоне от 0 до 500 000.");
        }

        if (preset.DurationSeconds <= 0 || preset.DurationSeconds > 300)
        {
            result.Errors.Add("Длительность эффекта должна быть больше 0 и не превышать 300 секунд.");
        }

        if (preset.OverdrawLayers < 0 || preset.OverdrawLayers > 32)
        {
            result.Errors.Add("Количество слоёв прозрачности (Overdraw) должно быть от 0 до 32.");
        }

        if (preset.ShaderComplexity < 1 || preset.ShaderComplexity > 5)
        {
            result.Errors.Add("Сложность шейдера должна быть от 1 до 5.");
        }

        if (string.IsNullOrWhiteSpace(preset.PrimaryColorHex) ||
            !System.Text.RegularExpressions.Regex.IsMatch(preset.PrimaryColorHex.Trim(), "^#[0-9A-Fa-f]{6}$"))
        {
            result.Errors.Add("Цвет эффекта должен быть указан в формате HEX (например, #B8FF00).");
        }

        if (!Enum.IsDefined(preset.VisualStyle))
        {
            result.Errors.Add("Выбран некорректный визуальный стиль эффекта.");
        }

        if (!Enum.IsDefined(preset.Category))
        {
            result.Errors.Add("Выбрана некорректная категория спецэффекта.");
        }

        if (!Enum.IsDefined(preset.Engine))
        {
            result.Errors.Add("Выбран некорректный движок.");
        }

        if (!Enum.IsDefined(preset.Platform))
        {
            result.Errors.Add("Выбрана некорректная целевая платформа.");
        }

        return result;
    }
}

namespace VfxManager.Core.Models;

/// <summary>
/// Результат оценки производительности спецэффекта под выбранную платформу.
/// </summary>
public class PerformanceReport
{
    /// <summary>
    /// Процент использования расчётного бюджета платформы (0–100% — норма, >100% — превышение).
    /// </summary>
    public double LoadPercent { get; set; }

    /// <summary>
    /// Итоговый уровень нагрузки.
    /// </summary>
    public LoadLevel Level { get; set; }

    /// <summary>
    /// Признак того, что эффект укладывается в бюджет выбранной платформы.
    /// </summary>
    public bool IsWithinBudget { get; set; }

    /// <summary>
    /// Краткое описание лимитов целевой платформы.
    /// </summary>
    public string PlatformBudgetSummary { get; set; } = string.Empty;

    /// <summary>
    /// Практическая рекомендация по оптимизации эффекта.
    /// </summary>
    public string Recommendation { get; set; } = string.Empty;
}

/// <summary>
/// Результат валидации данных пресета.
/// </summary>
public class ValidationResult
{
    /// <summary>
    /// Признак успешного прохождения всех проверок.
    /// </summary>
    public bool IsValid => Errors.Count == 0;

    /// <summary>
    /// Список сообщений об обнаруженных ошибках ввода.
    /// </summary>
    public List<string> Errors { get; } = new();
}

/// <summary>
/// Параметры фильтрации каталога пресетов.
/// </summary>
public class PresetFilter
{
    /// <summary>
    /// Строка поиска по названию, тегам и заметкам.
    /// </summary>
    public string? SearchText { get; set; }

    /// <summary>
    /// Фильтр по категории эффекта (null — все категории).
    /// </summary>
    public VfxCategory? Category { get; set; }

    /// <summary>
    /// Фильтр по движку (null — все движки).
    /// </summary>
    public EngineType? Engine { get; set; }

    /// <summary>
    /// Фильтр по целевой платформе (null — все платформы).
    /// </summary>
    public TargetPlatform? Platform { get; set; }
}

/// <summary>
/// Универсальный результат выполнения операции фасада каталога.
/// </summary>
/// <typeparam name="T">Тип возвращаемых данных при успешном выполнении.</typeparam>
public class OperationResult<T>
{
    /// <summary>
    /// Признак успешного завершения операции.
    /// </summary>
    public bool IsSuccess { get; private set; }

    /// <summary>
    /// Полезные данные результата.
    /// </summary>
    public T? Data { get; private set; }

    /// <summary>
    /// Сообщение об ошибке при неудачном выполнении.
    /// </summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>
    /// Список ошибок валидации, если операция отклонена проверкой.
    /// </summary>
    public IReadOnlyList<string> ValidationErrors { get; private set; } = Array.Empty<string>();

    /// <summary>
    /// Создаёт успешный результат операции.
    /// </summary>
    /// <param name="data">Возвращаемое значение.</param>
    /// <returns>Экземпляр <see cref="OperationResult{T}"/> со статусом успеха.</returns>
    public static OperationResult<T> Success(T data)
    {
        return new OperationResult<T> { IsSuccess = true, Data = data };
    }

    /// <summary>
    /// Создаёт неуспешный результат операции с текстом ошибки.
    /// </summary>
    /// <param name="errorMessage">Описание причины сбоя.</param>
    /// <param name="validationErrors">Необязательный список ошибок валидации.</param>
    /// <returns>Экземпляр <see cref="OperationResult{T}"/> со статусом ошибки.</returns>
    public static OperationResult<T> Failure(string errorMessage, IReadOnlyList<string>? validationErrors = null)
    {
        return new OperationResult<T>
        {
            IsSuccess = false,
            ErrorMessage = errorMessage,
            ValidationErrors = validationErrors ?? Array.Empty<string>()
        };
    }
}

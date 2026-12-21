using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using VfxManager.Core.Models;

namespace VfxManager.Wpf.Services;

/// <summary>
/// Ответ API на операцию отмены последнего изменения.
/// </summary>
public class UndoResponseDto
{
    /// <summary>Описание отменённого действия.</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>Доступны ли ещё шаги отмены.</summary>
    public bool CanUndo { get; set; }
}

/// <summary>
/// Ответ API о статусе сервиса.
/// </summary>
public class ApiStatusDto
{
    /// <summary>Статус доступности API.</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>Признак доступности операции Undo.</summary>
    public bool CanUndo { get; set; }
}

/// <summary>
/// Контракт HTTP-клиента взаимодействия с локальным REST API каталога VFX.
/// </summary>
public interface IVfxApiClient
{
    /// <summary>
    /// Проверяет доступность API и состояние стека отмены.
    /// </summary>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Статус API либо null при недоступности.</returns>
    Task<ApiStatusDto?> GetStatusAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Загружает список пресетов с учётом фильтра.
    /// </summary>
    /// <param name="filter">Параметры фильтрации.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Список пресетов.</returns>
    Task<List<VfxPreset>> GetPresetsAsync(PresetFilter? filter = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Отправляет запрос на создание нового пресета.
    /// </summary>
    /// <param name="preset">Создаваемый пресет.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Результат операции с созданным пресетом.</returns>
    Task<OperationResult<VfxPreset>> CreatePresetAsync(VfxPreset preset, CancellationToken cancellationToken = default);

    /// <summary>
    /// Отправляет запрос на обновление существующего пресета.
    /// </summary>
    /// <param name="preset">Обновляемый пресет.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Результат операции с обновлённым пресетом.</returns>
    Task<OperationResult<VfxPreset>> UpdatePresetAsync(VfxPreset preset, CancellationToken cancellationToken = default);

    /// <summary>
    /// Отправляет запрос на удаление пресета по идентификатору.
    /// </summary>
    /// <param name="id">Идентификатор удаляемого пресета.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Результат удаления.</returns>
    Task<OperationResult<bool>> DeletePresetAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Запрашивает расчёт производительности пресета через API.
    /// </summary>
    /// <param name="preset">Пресет для оценки.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Отчёт о производительности.</returns>
    Task<PerformanceReport> EvaluateAsync(VfxPreset preset, CancellationToken cancellationToken = default);

    /// <summary>
    /// Отправляет запрос на отмену последнего изменения (паттерн «Хранитель»).
    /// </summary>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Результат операции отмены.</returns>
    Task<OperationResult<UndoResponseDto>> UndoAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// HTTP-клиент для асинхронной работы WPF-приложения с VfxManager.Api.
/// </summary>
public class VfxApiClient : IVfxApiClient
{
    private readonly HttpClient _httpClient;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>
    /// Инициализирует клиент с настроенным экземпляром <see cref="HttpClient"/>.
    /// </summary>
    /// <param name="httpClient">HTTP-клиент с базовым адресом API.</param>
    public VfxApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    }

    /// <inheritdoc />
    public async Task<ApiStatusDto?> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _httpClient.GetFromJsonAsync<ApiStatusDto>("api/presets/status", JsonOptions, cancellationToken);
        }
        catch
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<List<VfxPreset>> GetPresetsAsync(PresetFilter? filter = null, CancellationToken cancellationToken = default)
    {
        var queryParts = new List<string>();
        if (filter is not null)
        {
            if (!string.IsNullOrWhiteSpace(filter.SearchText))
            {
                queryParts.Add($"search={Uri.EscapeDataString(filter.SearchText.Trim())}");
            }

            if (filter.Category.HasValue)
            {
                queryParts.Add($"category={(int)filter.Category.Value}");
            }

            if (filter.Engine.HasValue)
            {
                queryParts.Add($"engine={(int)filter.Engine.Value}");
            }

            if (filter.Platform.HasValue)
            {
                queryParts.Add($"platform={(int)filter.Platform.Value}");
            }
        }

        string url = queryParts.Count > 0 ? $"api/presets?{string.Join("&", queryParts)}" : "api/presets";
        var result = await _httpClient.GetFromJsonAsync<List<VfxPreset>>(url, JsonOptions, cancellationToken);
        return result ?? new List<VfxPreset>();
    }

    /// <inheritdoc />
    public async Task<OperationResult<VfxPreset>> CreatePresetAsync(VfxPreset preset, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync("api/presets", preset, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            var created = await response.Content.ReadFromJsonAsync<VfxPreset>(JsonOptions, cancellationToken);
            return OperationResult<VfxPreset>.Success(created!);
        }

        return await ParseErrorAsync<VfxPreset>(response, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<OperationResult<VfxPreset>> UpdatePresetAsync(VfxPreset preset, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PutAsJsonAsync($"api/presets/{preset.Id}", preset, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            var updated = await response.Content.ReadFromJsonAsync<VfxPreset>(JsonOptions, cancellationToken);
            return OperationResult<VfxPreset>.Success(updated!);
        }

        return await ParseErrorAsync<VfxPreset>(response, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<OperationResult<bool>> DeletePresetAsync(int id, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.DeleteAsync($"api/presets/{id}", cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            return OperationResult<bool>.Success(true);
        }

        return await ParseErrorAsync<bool>(response, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<PerformanceReport> EvaluateAsync(VfxPreset preset, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync("api/presets/evaluate", preset, cancellationToken);
        response.EnsureSuccessStatusCode();
        var report = await response.Content.ReadFromJsonAsync<PerformanceReport>(JsonOptions, cancellationToken);
        return report ?? new PerformanceReport();
    }

    /// <inheritdoc />
    public async Task<OperationResult<UndoResponseDto>> UndoAsync(CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsync("api/presets/undo", null, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            var dto = await response.Content.ReadFromJsonAsync<UndoResponseDto>(JsonOptions, cancellationToken);
            return OperationResult<UndoResponseDto>.Success(dto!);
        }

        return await ParseErrorAsync<UndoResponseDto>(response, cancellationToken);
    }

    /// <summary>
    /// Извлекает текст ошибки и список ошибок валидации из неуспешного HTTP-ответа API.
    /// </summary>
    /// <typeparam name="T">Целевой тип результата операции.</typeparam>
    /// <param name="response">HTTP-ответ с кодом ошибки.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Экземпляр <see cref="OperationResult{T}"/> с описанием ошибки.</returns>
    private static async Task<OperationResult<T>> ParseErrorAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        string body = await response.Content.ReadAsStringAsync(cancellationToken);
        try
        {
            using var doc = JsonDocument.Parse(body);
            string message = doc.RootElement.TryGetProperty("error", out var errProp)
                ? errProp.GetString() ?? "Ошибка запроса к API."
                : "Ошибка запроса к API.";

            var validationErrors = new List<string>();
            if (doc.RootElement.TryGetProperty("errors", out var errorsProp) && errorsProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in errorsProp.EnumerateArray())
                {
                    if (item.GetString() is { } text)
                    {
                        validationErrors.Add(text);
                    }
                }
            }

            return OperationResult<T>.Failure(message, validationErrors);
        }
        catch
        {
            return OperationResult<T>.Failure($"Ошибка API ({(int)response.StatusCode}).");
        }
    }
}

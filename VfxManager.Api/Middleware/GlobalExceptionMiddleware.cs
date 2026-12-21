using System.Net;
using System.Text.Json;
using Serilog;

namespace VfxManager.Api.Middleware;

/// <summary>
/// Промежуточный слой глобального перехвата необработанных исключений API.
/// </summary>
public class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;

    /// <summary>
    /// Инициализирует middleware с делегатом следующего этапа конвейера.
    /// </summary>
    /// <param name="next">Следующий обработчик HTTP-запроса.</param>
    public GlobalExceptionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    /// <summary>
    /// Перехватывает исключения во время обработки запроса и возвращает корректный JSON-ответ.
    /// </summary>
    /// <param name="context">Контекст текущего HTTP-запроса.</param>
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Необработанная ошибка при обработке запроса {Method} {Path}", context.Request.Method, context.Request.Path);
            context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
            context.Response.ContentType = "application/json; charset=utf-8";

            var payload = new
            {
                error = "Внутренняя ошибка сервера API.",
                details = ex.Message
            };

            await context.Response.WriteAsync(JsonSerializer.Serialize(payload));
        }
    }
}

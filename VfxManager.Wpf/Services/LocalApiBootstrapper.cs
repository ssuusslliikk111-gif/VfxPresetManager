using System.Diagnostics;
using System.IO;
using Serilog;

namespace VfxManager.Wpf.Services;

/// <summary>
/// Служебный класс автоматического запуска локального процесса VfxManager.Api при старте WPF-клиента.
/// </summary>
public class LocalApiBootstrapper : IDisposable
{
    private Process? _apiProcess;

    /// <summary>
    /// Проверяет доступность API и при необходимости запускает локальный сервер из соседнего каталога сборки.
    /// </summary>
    /// <param name="apiClient">Клиент для проверки статуса API.</param>
    /// <returns>True, если API готов к работе; иначе false.</returns>
    public async Task<bool> EnsureApiRunningAsync(IVfxApiClient apiClient)
    {
        if (await apiClient.GetStatusAsync() is not null)
        {
            return true;
        }

        string? apiExe = FindApiExecutable();
        if (apiExe is null)
        {
            Log.Warning("Исполняемый файл VfxManager.Api.exe не найден для автозапуска.");
            return false;
        }

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = apiExe,
                WorkingDirectory = Path.GetDirectoryName(apiExe)!,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            _apiProcess = Process.Start(startInfo);
            Log.Information("Автоматически запущен локальный VfxManager.Api из {Path}", apiExe);

            for (int attempt = 0; attempt < 25; attempt++)
            {
                await Task.Delay(250);
                if (await apiClient.GetStatusAsync() is not null)
                {
                    return true;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Ошибка при попытке автозапуска VfxManager.Api");
        }

        return false;
    }

    /// <summary>
    /// Ищет собранный VfxManager.Api.exe относительно каталога запуска WPF-приложения.
    /// </summary>
    /// <returns>Полный путь к исполняемому файлу API либо null.</returns>
    private static string? FindApiExecutable()
    {
        string baseDir = AppContext.BaseDirectory;
        string[] candidates =
        [
            Path.Combine(baseDir, "VfxManager.Api.exe"),
            Path.GetFullPath(Path.Combine(baseDir, @"..\Api\VfxManager.Api.exe")),
            Path.GetFullPath(Path.Combine(baseDir, @"..\..\..\..\VfxManager.Api\bin\Debug\net10.0\VfxManager.Api.exe")),
            Path.GetFullPath(Path.Combine(baseDir, @"..\..\..\..\VfxManager.Api\bin\Release\net10.0\VfxManager.Api.exe"))
        ];

        return candidates.FirstOrDefault(File.Exists);
    }

    /// <summary>
    /// Корректно завершает запущенный этим приложением процесс API при выходе.
    /// </summary>
    public void Dispose()
    {
        try
        {
            if (_apiProcess is { HasExited: false })
            {
                _apiProcess.Kill(entireProcessTree: true);
                _apiProcess.Dispose();
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Не удалось остановить дочерний процесс VfxManager.Api");
        }
    }
}

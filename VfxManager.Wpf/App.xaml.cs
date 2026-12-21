using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using VfxManager.Core.Interfaces;
using VfxManager.Core.Services;
using VfxManager.Wpf.Services;
using VfxManager.Wpf.ViewModels;

namespace VfxManager.Wpf;

/// <summary>
/// Точка входа WPF-приложения с настройкой Dependency Injection, Serilog и перехвата исключений.
/// </summary>
public partial class App : Application
{
    private ServiceProvider? _serviceProvider;

    /// <summary>
    /// Инициализирует логирование, контейнер зависимостей и отображает главное окно.
    /// </summary>
    /// <param name="e">Аргументы запуска приложения.</param>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(Path.Combine(AppContext.BaseDirectory, "logs", "wpf-.log"), rollingInterval: RollingInterval.Day)
            .CreateLogger();

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;

        var services = new ServiceCollection();
        ConfigureServices(services);
        _serviceProvider = services.BuildServiceProvider();

        var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
        mainWindow.Show();
    }

    /// <summary>
    /// Регистрирует сервисы, ViewModel и окна в DI-контейнере.
    /// </summary>
    /// <param name="services">Коллекция дескрипторов сервисов.</param>
    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IPresetValidator, VfxPresetValidator>();
        services.AddSingleton<IPerformanceEvaluator, VfxPerformanceEvaluator>();
        services.AddSingleton<IVfxCodeGenerator, VfxCodeGenerator>();
        services.AddSingleton<IVfxTextureGenerator, VfxTextureGenerator>();
        services.AddSingleton<IAppStateService, AppStateService>();
        services.AddSingleton<LocalApiBootstrapper>();

        services.AddSingleton<IVfxApiClient>(_ =>
        {
            var httpClient = new HttpClient
            {
                BaseAddress = new Uri(AppMetadata.ApiBaseUrl),
                Timeout = TimeSpan.FromSeconds(10)
            };
            return new VfxApiClient(httpClient);
        });

        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();
    }

    /// <summary>
    /// Перехватывает необработанные исключения UI-потока, предотвращая аварийное закрытие программы.
    /// </summary>
    /// <param name="sender">Источник события.</param>
    /// <param name="e">Аргументы исключения диспетчера.</param>
    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error(e.Exception, "Необработанное исключение UI-потока");
        MessageBox.Show(
            $"Произошла ошибка: {e.Exception.Message}\nПодробности записаны в журнал logs/wpf-.log.",
            "VFX Preset Manager",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        e.Handled = true;
    }

    /// <summary>
    /// Записывает критические исключения домена приложения в журнал Serilog.
    /// </summary>
    /// <param name="sender">Источник события.</param>
    /// <param name="e">Аргументы события домена.</param>
    private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            Log.Fatal(ex, "Критическое исключение домена приложения");
        }
    }

    /// <summary>
    /// Освобождает ресурсы DI-контейнера, останавливает локальный API и сбрасывает буфер Serilog.
    /// </summary>
    /// <param name="e">Аргументы завершения приложения.</param>
    protected override void OnExit(ExitEventArgs e)
    {
        _serviceProvider?.GetService<LocalApiBootstrapper>()?.Dispose();
        _serviceProvider?.Dispose();
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}

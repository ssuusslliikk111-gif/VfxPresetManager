using System.ComponentModel;
using System.Windows;
using VfxManager.Wpf.ViewModels;
using VfxManager.Wpf.Views;

namespace VfxManager.Wpf;

/// <summary>
/// Главное окно десктоп-приложения VFX Preset Manager.
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    /// <summary>
    /// Инициализирует главное окно и связывает его с <see cref="MainViewModel"/>.
    /// </summary>
    /// <param name="viewModel">Главная ViewModel, внедрённая через DI.</param>
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        DataContext = _viewModel;
        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
    }

    /// <summary>
    /// Выполняет асинхронную загрузку данных и восстановление размеров окна при старте.
    /// </summary>
    /// <param name="sender">Источник события.</param>
    /// <param name="e">Аргументы события.</param>
    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        var saved = await _viewModel.InitializeAsync();
        if (saved.WindowWidth >= MinWidth && saved.WindowHeight >= MinHeight)
        {
            Width = saved.WindowWidth;
            Height = saved.WindowHeight;
        }
    }

    /// <summary>
    /// Сохраняет состояние фильтров, выбранного пресета и размеров окна перед закрытием.
    /// </summary>
    /// <param name="sender">Источник события.</param>
    /// <param name="e">Аргументы отмены закрытия.</param>
    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        _viewModel.SaveUiState(Width, Height);
    }

    /// <summary>
    /// Открывает модальное окно «О курсовом проекте».
    /// </summary>
    /// <param name="sender">Источник события.</param>
    /// <param name="e">Аргументы маршрутизируемого события.</param>
    private void AboutMenuItem_Click(object sender, RoutedEventArgs e)
    {
        var about = new AboutWindow { Owner = this };
        about.ShowDialog();
    }

    /// <summary>
    /// Устанавливает выбранный цвет из быстрой палитры для 3D-эффекта и экспорта.
    /// </summary>
    /// <param name="sender">Кнопка цветового образца.</param>
    /// <param name="e">Аргументы события.</param>
    private void ColorSwatch_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button { Tag: string hex })
        {
            _viewModel.EditPrimaryColorHex = hex;
        }
    }

    /// <summary>
    /// Зацикливает воспроизведение видео-превью спецэффекта.
    /// </summary>
    /// <param name="sender">Видеоплеер MediaElement.</param>
    /// <param name="e">Аргументы события.</param>
    private void PreviewVideoPlayer_MediaEnded(object sender, RoutedEventArgs e)
    {
        PreviewVideoPlayer.Position = TimeSpan.Zero;
        PreviewVideoPlayer.Play();
    }

    /// <summary>
    /// Обрабатывает перетаскивание файлов (.mp4, .png, .prefab, .cs, .hlsl) в окно приложения.
    /// </summary>
    /// <param name="sender">Источник события.</param>
    /// <param name="e">Данные перетаскивания.</param>
    private async void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            await _viewModel.HandleDroppedFilesAsync(files);
        }
    }

    /// <summary>
    /// Открывает окно генерации и экспорта кода текущего пресета для Unity (C#) или Unreal Engine 5 (HLSL).
    /// </summary>
    /// <param name="sender">Источник события.</param>
    /// <param name="e">Аргументы события.</param>
    private void ExportCodeButton_Click(object sender, RoutedEventArgs e)
    {
        var generated = _viewModel.GenerateCurrentEngineCode();
        if (generated is null)
        {
            return;
        }

        var dialog = new CodeExportWindow(generated.Value.FileName, generated.Value.SourceCode)
        {
            Owner = this
        };
        dialog.ShowDialog();
    }

    /// <summary>
    /// Завершает работу приложения по команде из меню «Файл».
    /// </summary>
    /// <param name="sender">Источник события.</param>
    /// <param name="e">Аргументы маршрутизируемого события.</param>
    private void ExitMenuItem_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}

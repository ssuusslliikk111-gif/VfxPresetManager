using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace VfxManager.Wpf.Views;

/// <summary>
/// Окно предпросмотра и сохранения сгенерированного кода спецэффекта для Unity (C#) или Unreal Engine 5 (HLSL).
/// </summary>
public partial class CodeExportWindow : Window
{
    private readonly string _suggestedFileName;
    private readonly string _sourceCode;

    /// <summary>
    /// Инициализирует окно экспорта кода.
    /// </summary>
    /// <param name="fileName">Рекомендуемое имя файла (.cs или .hlsl).</param>
    /// <param name="sourceCode">Сгенерированный исходный код.</param>
    public CodeExportWindow(string fileName, string sourceCode)
    {
        InitializeComponent();
        _suggestedFileName = fileName;
        _sourceCode = sourceCode;
        FileNameTextBlock.Text = $"EXPORT // {fileName}";
        CodeTextBox.Text = sourceCode;
    }

    /// <summary>
    /// Копирует сгенерированный код в буфер обмена.
    /// </summary>
    /// <param name="sender">Источник события.</param>
    /// <param name="e">Аргументы события.</param>
    private void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        Clipboard.SetText(_sourceCode);
        MessageBox.Show("Код скопирован в буфер обмена.", "VFX Preset Manager", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    /// <summary>
    /// Сохраняет сгенерированный файл (.cs или .hlsl) на диск.
    /// </summary>
    /// <param name="sender">Источник события.</param>
    /// <param name="e">Аргументы события.</param>
    private void SaveFileButton_Click(object sender, RoutedEventArgs e)
    {
        bool isHlsl = _suggestedFileName.EndsWith(".hlsl", StringComparison.OrdinalIgnoreCase);
        var dialog = new SaveFileDialog
        {
            FileName = _suggestedFileName,
            Filter = isHlsl ? "HLSL файл (*.hlsl)|*.hlsl|Все файлы (*.*)|*.*" : "C# скрипт Unity (*.cs)|*.cs|Все файлы (*.*)|*.*"
        };

        if (dialog.ShowDialog() == true)
        {
            File.WriteAllText(dialog.FileName, _sourceCode);
            MessageBox.Show($"Файл сохранён:\n{dialog.FileName}", "VFX Preset Manager", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    /// <summary>
    /// Закрывает окно экспорта.
    /// </summary>
    /// <param name="sender">Источник события.</param>
    /// <param name="e">Аргументы события.</param>
    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}

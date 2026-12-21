using System.Windows;
using VfxManager.Wpf.Services;

namespace VfxManager.Wpf.Views;

/// <summary>
/// Диалоговое окно с обязательной информацией о курсовом проекте (тема, исполнитель, стек).
/// </summary>
public partial class AboutWindow : Window
{
    /// <summary>
    /// Инициализирует окно «О курсовом проекте» и заполняет метаданные.
    /// </summary>
    public AboutWindow()
    {
        InitializeComponent();
        TopicTextBlock.Text = AppMetadata.ProjectTopic;
        AuthorTextBlock.Text = AppMetadata.AuthorName;
        InstitutionTextBlock.Text = AppMetadata.Institution;
    }

    /// <summary>
    /// Закрывает диалоговое окно.
    /// </summary>
    /// <param name="sender">Источник события нажатия.</param>
    /// <param name="e">Аргументы маршрутизируемого события.</param>
    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}

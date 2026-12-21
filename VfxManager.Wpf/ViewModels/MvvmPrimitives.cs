using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace VfxManager.Wpf.ViewModels;

/// <summary>
/// Базовый класс для всех ViewModel с поддержкой уведомления об изменении свойств (MVVM).
/// </summary>
public abstract class BaseViewModel : INotifyPropertyChanged
{
    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Уведомляет привязки XAML об изменении значения свойства.
    /// </summary>
    /// <param name="propertyName">Имя изменённого свойства.</param>
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    /// <summary>
    /// Обновляет резервное поле и вызывает <see cref="OnPropertyChanged"/> при фактическом изменении значения.
    /// </summary>
    /// <typeparam name="T">Тип свойства.</typeparam>
    /// <param name="field">Ссылка на резервное поле.</param>
    /// <param name="value">Новое значение.</param>
    /// <param name="propertyName">Имя свойства.</param>
    /// <returns>True, если значение изменилось.</returns>
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}

/// <summary>
/// Синхронная команда для привязки кнопок и пунктов меню в MVVM.
/// </summary>
public class RelayCommand : ICommand
{
    private readonly Action _execute;
    private readonly Func<bool>? _canExecute;

    /// <summary>
    /// Инициализирует синхронную команду.
    /// </summary>
    /// <param name="execute">Выполняемое действие.</param>
    /// <param name="canExecute">Условие доступности команды.</param>
    public RelayCommand(Action execute, Func<bool>? canExecute = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }

    /// <inheritdoc />
    public event EventHandler? CanExecuteChanged;

    /// <inheritdoc />
    public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;

    /// <inheritdoc />
    public void Execute(object? parameter) => _execute();

    /// <summary>
    /// Принудительно обновляет состояние доступности команды в интерфейсе.
    /// </summary>
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

/// <summary>
/// Асинхронная команда для выполнения HTTP-запросов без блокировки потока UI.
/// </summary>
public class AsyncRelayCommand : ICommand
{
    private readonly Func<Task> _executeAsync;
    private readonly Func<bool>? _canExecute;
    private bool _isRunning;

    /// <summary>
    /// Инициализирует асинхронную команду.
    /// </summary>
    /// <param name="executeAsync">Асинхронная операция.</param>
    /// <param name="canExecute">Условие доступности команды.</param>
    public AsyncRelayCommand(Func<Task> executeAsync, Func<bool>? canExecute = null)
    {
        _executeAsync = executeAsync ?? throw new ArgumentNullException(nameof(executeAsync));
        _canExecute = canExecute;
    }

    /// <inheritdoc />
    public event EventHandler? CanExecuteChanged;

    /// <inheritdoc />
    public bool CanExecute(object? parameter) => !_isRunning && (_canExecute?.Invoke() ?? true);

    /// <inheritdoc />
    public async void Execute(object? parameter)
    {
        if (!CanExecute(parameter))
        {
            return;
        }

        _isRunning = true;
        RaiseCanExecuteChanged();
        try
        {
            await _executeAsync();
        }
        finally
        {
            _isRunning = false;
            RaiseCanExecuteChanged();
        }
    }

    /// <summary>
    /// Обновляет состояние доступности команды в интерфейсе.
    /// </summary>
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

/// <summary>
/// Элемент выпадающего списка с понятным русским названием значения перечисления.
/// </summary>
/// <typeparam name="T">Тип значения перечисления.</typeparam>
public class DisplayOption<T>
{
    /// <summary>Значение перечисления.</summary>
    public T Value { get; }

    /// <summary>Отображаемая подпись в интерфейсе.</summary>
    public string Label { get; }

    /// <summary>
    /// Инициализирует элемент списка.
    /// </summary>
    /// <param name="value">Значение элемента.</param>
    /// <param name="label">Читаемая подпись.</param>
    public DisplayOption(T value, string label)
    {
        Value = value;
        Label = label;
    }

    /// <summary>
    /// Возвращает читаемую подпись элемента.
    /// </summary>
    /// <returns>Строка подписи.</returns>
    public override string ToString() => Label;
}

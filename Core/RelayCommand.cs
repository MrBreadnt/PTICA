using System.Windows.Input;

namespace PTICA.Core;

// Класс RelayCommand: команда WPF для привязки к интерфейсу.
public sealed class RelayCommand : ICommand
{
    private readonly Action _execute;
    private readonly Func<bool>? _canExecute;

    // Функция RelayCommand: выполняет значимую функцию компонента.
    public RelayCommand(Action execute, Func<bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    // Функция CanExecute: проверяет доступность команды.
    public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;
    // Функция Execute: выполняет команду.
    public void Execute(object? parameter) => _execute();
    public event EventHandler? CanExecuteChanged;
    // Функция RaiseCanExecuteChanged: уведомляет о смене доступности команды.
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

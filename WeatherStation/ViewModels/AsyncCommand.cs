using System.Diagnostics;
using System.Windows.Input;

namespace WeatherStation.ViewModels;

/// <summary>
/// An ICommand that runs an async method. While it is running, CanExecute returns false,
/// so a double-tap cannot start the same work twice (bound buttons grey out automatically).
/// Any unexpected exception is caught and shown instead of crashing the app, because
/// ICommand.Execute has to be "async void".
/// </summary>
public class AsyncCommand : ICommand
{
    private readonly Func<object?, Task> _execute;
    private readonly Func<object?, bool>? _canExecute;
    private bool _isRunning;

    public AsyncCommand(Func<Task> execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute is null ? null : _ => canExecute())
    {
    }

    public AsyncCommand(Func<object?, Task> execute, Func<object?, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => !_isRunning && (_canExecute?.Invoke(parameter) ?? true);

    public async void Execute(object? parameter)
    {
        if (!CanExecute(parameter))
            return;

        _isRunning = true;
        RaiseCanExecuteChanged();
        try
        {
            await _execute(parameter);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[AsyncCommand] {ex}");
            await ErrorReporter.ShowAsync("Something went wrong", ex.Message);
        }
        finally
        {
            _isRunning = false;
            RaiseCanExecuteChanged();
        }
    }

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

/// <summary>Typed version: the command parameter (e.g. the tapped list item) is passed as T.</summary>
public class AsyncCommand<T> : AsyncCommand
{
    public AsyncCommand(Func<T, Task> execute)
        : base(p => p is T value ? execute(value) : Task.CompletedTask)
    {
    }
}

/// <summary>Shows an error dialog on the current page without ever throwing itself.</summary>
public static class ErrorReporter
{
    public static async Task ShowAsync(string title, string message)
    {
        try
        {
            var page = Shell.Current?.CurrentPage ?? Application.Current?.Windows.FirstOrDefault()?.Page;
            if (page is not null)
                await page.DisplayAlertAsync(title, message, "OK");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[ErrorReporter] Could not show alert: {ex}");
        }
    }
}

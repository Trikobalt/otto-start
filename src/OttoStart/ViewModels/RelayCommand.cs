using System.Windows.Input;

namespace OttoStart.ViewModels;

/// <summary>A command that runs an action; always executable. UI thread.</summary>
public sealed class RelayCommand(Action execute) : ICommand
{
    public event EventHandler? CanExecuteChanged
    {
        add { }
        remove { }
    }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter) => execute();
}

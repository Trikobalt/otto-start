using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace OttoStart.ViewModels;

/// <summary>Base for view models: <see cref="INotifyPropertyChanged"/> with a <see cref="Set{T}"/> helper. UI thread.</summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    /// <summary>Sets the field and raises <see cref="PropertyChanged"/> if the value changed; returns whether it did.</summary>
    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }
}

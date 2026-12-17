using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace WeatherStation.ViewModels;

/// <summary>
/// Minimal INotifyPropertyChanged base class (the Community Toolkit is not allowed, so this is
/// written by hand). When a property changes, PropertyChanged tells bound controls to update.
/// </summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Sets the field and raises PropertyChanged only if the value really changed.</summary>
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

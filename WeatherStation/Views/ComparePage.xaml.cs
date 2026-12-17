using System.Diagnostics;
using WeatherStation.ViewModels;

namespace WeatherStation.Views;

public partial class ComparePage : ContentPage
{
    private readonly CompareViewModel _vm;

    public ComparePage(CompareViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            await _vm.OnAppearingAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[ComparePage] {ex}");
            await ErrorReporter.ShowAsync("Could not compare", ex.Message);
        }
    }
}

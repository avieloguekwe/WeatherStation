using System.Diagnostics;
using WeatherStation.ViewModels;

namespace WeatherStation.Views;

public partial class PlacesPage : ContentPage
{
    private readonly PlacesViewModel _vm;

    public PlacesPage(PlacesViewModel vm)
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
            Debug.WriteLine($"[PlacesPage] {ex}");
            await ErrorReporter.ShowAsync("Could not load places", ex.Message);
        }
    }
}

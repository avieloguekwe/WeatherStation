using System.Diagnostics;
using WeatherStation.ViewModels;

namespace WeatherStation.Views;

public partial class PlannerPage : ContentPage
{
    private readonly PlannerViewModel _vm;

    public PlannerPage(PlannerViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
        _vm.FilterChanged += OnFilterChanged;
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
            Debug.WriteLine($"[PlannerPage] {ex}");
            await ErrorReporter.ShowAsync("Could not load the planner", ex.Message);
        }
    }

    /// <summary>Small slide/fade so switching between Upcoming / Completed / All feels responsive.</summary>
    private async void OnFilterChanged(object? sender, EventArgs e)
    {
        if (!_vm.AnimationsEnabled)
            return;
        try
        {
            ActivitiesList.Opacity = 0;
            ActivitiesList.TranslationX = 30;
            await Task.WhenAll(
                ActivitiesList.FadeToAsync(1, 250),
                ActivitiesList.TranslateToAsync(0, 0, 250, Easing.CubicOut));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[PlannerPage] animation: {ex.Message}");
        }
    }
}

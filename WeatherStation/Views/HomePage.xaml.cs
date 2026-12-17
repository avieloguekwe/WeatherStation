using System.Diagnostics;
using WeatherStation.ViewModels;

namespace WeatherStation.Views;

public partial class HomePage : ContentPage
{
    private const double WideLayoutWidth = 900;

    private readonly HomeViewModel _vm;
    private bool _isWide;

    public HomePage(HomeViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
        _vm.DataShown += OnDataShown;
        _vm.FavouriteToggled += OnFavouriteToggled;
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
            Debug.WriteLine($"[HomePage] {ex}");
            await ErrorReporter.ShowAsync("Could not load", ex.Message);
        }
    }

    /// <summary>
    /// Responsive layout: on a wide window (desktop) the daily forecast moves into a second
    /// column next to the current conditions; on a phone it sits underneath.
    /// </summary>
    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);

        bool wide = width >= WideLayoutWidth;
        if (wide == _isWide)
            return;
        _isWide = wide;

        LayoutRoot.ColumnDefinitions = wide
            ? new ColumnDefinitionCollection(new ColumnDefinition(new GridLength(1.3, GridUnitType.Star)), new ColumnDefinition(GridLength.Star))
            : new ColumnDefinitionCollection(new ColumnDefinition(GridLength.Star));

        Grid.SetRow(SideColumn, wide ? 0 : 1);
        Grid.SetColumn(SideColumn, wide ? 1 : 0);
        Grid.SetColumnSpan(Credit, wide ? 2 : 1);
    }

    private async void OnMoreClicked(object? sender, EventArgs e)
    {
        try
        {
            string? choice = await DisplayActionSheetAsync(_vm.LocationName, "Cancel", null,
                "Refresh now", "Choose a photo for this place", "Remove photo", "Choose another place");

            switch (choice)
            {
                case "Refresh now": _vm.RefreshCommand.Execute(null); break;
                case "Choose a photo for this place": _vm.ChangePhotoCommand.Execute(null); break;
                case "Remove photo": _vm.RemovePhotoCommand.Execute(null); break;
                case "Choose another place": _vm.ChoosePlaceCommand.Execute(null); break;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[HomePage] {ex}");
        }
    }

    // ---------- animations (skipped when "Animations" is off in Settings) ----------

    private async void OnDataShown(object? sender, EventArgs e)
    {
        if (!_vm.AnimationsEnabled)
            return;

        try
        {
            ConditionImage.Scale = 0.6;
            ConditionImage.Opacity = 0;
            DaysList.Opacity = 0;
            DaysList.TranslationY = 24;

            await Task.WhenAll(
                ConditionImage.ScaleToAsync(1, 500, Easing.SpringOut),
                ConditionImage.FadeToAsync(1, 300),
                DaysList.FadeToAsync(1, 450, Easing.CubicOut),
                DaysList.TranslateToAsync(0, 0, 450, Easing.CubicOut));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[HomePage] animation: {ex.Message}");
        }
    }

    private async void OnFavouriteToggled(object? sender, EventArgs e)
    {
        if (!_vm.AnimationsEnabled)
            return;

        try
        {
            await StarButton.ScaleToAsync(1.45, 120, Easing.CubicOut);
            await StarButton.ScaleToAsync(1, 250, Easing.SpringOut);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[HomePage] animation: {ex.Message}");
        }
    }
}

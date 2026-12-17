using WeatherStation.Services;

namespace WeatherStation;

public partial class App : Application
{
    private readonly SettingsService _settings;

    // SettingsService is supplied by dependency injection (registered in MauiProgram).
    public App(SettingsService settings)
    {
        InitializeComponent();
        _settings = settings;

        // Apply theme and text size before the first page appears.
        _settings.Apply();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(new AppShell())
        {
            Title = "Weather Station",
            // Stops the Windows window being dragged smaller than a phone screen.
            MinimumWidth = 360,
            MinimumHeight = 560,
        };
        return window;
    }
}

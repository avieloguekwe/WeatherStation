using WeatherStation.Models;

namespace WeatherStation.Services;

/// <summary>
/// Owns the current <see cref="AppSettings"/>: loads them at start-up, applies the theme and
/// text size, saves every change and tells the rest of the app through <see cref="SettingsChanged"/>.
/// </summary>
public class SettingsService
{
    private const string FileName = "settings.json";
    private readonly JsonFileStore _store;

    public SettingsService(JsonFileStore store)
    {
        _store = store;
        Current = _store.Load<AppSettings>(FileName);
        Current.Normalise();
    }

    public AppSettings Current { get; }

    public event EventHandler? SettingsChanged;

    /// <summary>Changes one or more settings, applies them, saves them and raises <see cref="SettingsChanged"/>.</summary>
    public async Task UpdateAsync(Action<AppSettings> change)
    {
        change(Current);
        Current.Normalise();
        Apply();
        SettingsChanged?.Invoke(this, EventArgs.Empty);
        await _store.SaveAsync(FileName, Current);
    }

    public async Task ResetAsync()
    {
        await UpdateAsync(s =>
        {
            var defaults = new AppSettings();
            s.TemperatureUnit = defaults.TemperatureUnit;
            s.WindUnit = defaults.WindUnit;
            s.Theme = defaults.Theme;
            s.TextSize = defaults.TextSize;
            s.DefaultLocationId = defaults.DefaultLocationId;
            s.ForecastDays = defaults.ForecastDays;
            s.RefreshIntervalMinutes = defaults.RefreshIntervalMinutes;
            s.AnimationsEnabled = defaults.AnimationsEnabled;
            s.RainWarningPercent = defaults.RainWarningPercent;
            s.WindWarningKmh = defaults.WindWarningKmh;
        });
    }

    /// <summary>Applies the settings that change the look of the whole app.</summary>
    public void Apply()
    {
        var app = Application.Current;
        if (app is null)
            return;

        app.UserAppTheme = Current.Theme switch
        {
            ThemePreference.Light => AppTheme.Light,
            ThemePreference.Dark => AppTheme.Dark,
            _ => AppTheme.Unspecified, // follow the operating system
        };

        // Styles use {DynamicResource FontBody} etc., so replacing these values
        // resizes text on every page immediately.
        double scale = Current.TextSize switch
        {
            TextSizePreference.Small => 0.88,
            TextSizePreference.Large => 1.18,
            _ => 1.0,
        };
        app.Resources["FontCaption"] = 12 * scale;
        app.Resources["FontBody"] = 15 * scale;
        app.Resources["FontSubtitle"] = 18 * scale;
        app.Resources["FontTitle"] = 24 * scale;
        app.Resources["FontHero"] = 64 * scale;
    }
}

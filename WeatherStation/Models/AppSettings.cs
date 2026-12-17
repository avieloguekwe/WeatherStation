namespace WeatherStation.Models;

public enum TemperatureUnit { Celsius, Fahrenheit }

public enum WindSpeedUnit { KilometresPerHour, MilesPerHour, MetresPerSecond, Knots }

public enum ThemePreference { System, Light, Dark }

public enum TextSizePreference { Small, Normal, Large }

/// <summary>User preferences, saved to settings.json. Every setting here changes the app's behaviour.</summary>
public class AppSettings
{
    public static readonly int[] RefreshOptions = [15, 30, 60, 180];
    public static readonly int[] ForecastDayOptions = [7, 14];

    public TemperatureUnit TemperatureUnit { get; set; } = TemperatureUnit.Celsius;
    public WindSpeedUnit WindUnit { get; set; } = WindSpeedUnit.KilometresPerHour;
    public ThemePreference Theme { get; set; } = ThemePreference.System;
    public TextSizePreference TextSize { get; set; } = TextSizePreference.Normal;

    /// <summary>Location shown at start-up. Null means "the last place I looked at".</summary>
    public string? DefaultLocationId { get; set; }

    /// <summary>How many days the home page lists (7 or 14).</summary>
    public int ForecastDays { get; set; } = 7;

    /// <summary>A cached forecast younger than this is reused instead of calling the API.</summary>
    public int RefreshIntervalMinutes { get; set; } = 30;

    public bool AnimationsEnabled { get; set; } = true;

    /// <summary>Planner: rain chance (%) at or above which an outdoor activity is flagged.</summary>
    public int RainWarningPercent { get; set; } = 50;

    /// <summary>Planner: wind speed (km/h) at or above which an outdoor activity is flagged.</summary>
    public int WindWarningKmh { get; set; } = 40;

    /// <summary>
    /// Repairs values that could have been edited by hand or saved by an older version,
    /// so a damaged settings file can never put the app in an impossible state.
    /// </summary>
    public void Normalise()
    {
        if (!Enum.IsDefined(TemperatureUnit)) TemperatureUnit = TemperatureUnit.Celsius;
        if (!Enum.IsDefined(WindUnit)) WindUnit = WindSpeedUnit.KilometresPerHour;
        if (!Enum.IsDefined(Theme)) Theme = ThemePreference.System;
        if (!Enum.IsDefined(TextSize)) TextSize = TextSizePreference.Normal;
        if (!ForecastDayOptions.Contains(ForecastDays)) ForecastDays = 7;
        if (!RefreshOptions.Contains(RefreshIntervalMinutes)) RefreshIntervalMinutes = 30;
        RainWarningPercent = Math.Clamp(RainWarningPercent, 10, 100);
        WindWarningKmh = Math.Clamp(WindWarningKmh, 10, 120);
        if (string.IsNullOrWhiteSpace(DefaultLocationId)) DefaultLocationId = null;
    }
}

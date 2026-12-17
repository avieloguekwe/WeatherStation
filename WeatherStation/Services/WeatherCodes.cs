namespace WeatherStation.Services;

/// <summary>
/// Translates WMO weather codes (used by Open-Meteo) into text, an icon file name and
/// a pair of background colours for the home page.
/// See the "WMO Weather interpretation codes" table at https://open-meteo.com/en/docs.
/// </summary>
public static class WeatherCodes
{
    public static string Describe(int? code) => code switch
    {
        0 => "Clear sky",
        1 => "Mainly clear",
        2 => "Partly cloudy",
        3 => "Overcast",
        45 => "Fog",
        48 => "Freezing fog",
        51 => "Light drizzle",
        53 => "Drizzle",
        55 => "Heavy drizzle",
        56 or 57 => "Freezing drizzle",
        61 => "Light rain",
        63 => "Rain",
        65 => "Heavy rain",
        66 or 67 => "Freezing rain",
        71 => "Light snow",
        73 => "Snow",
        75 => "Heavy snow",
        77 => "Snow grains",
        80 => "Light showers",
        81 => "Showers",
        82 => "Violent showers",
        85 => "Snow showers",
        86 => "Heavy snow showers",
        95 => "Thunderstorm",
        96 or 99 => "Thunderstorm with hail",
        null => "No data",
        _ => "Unknown",
    };

    /// <summary>Image file name in Resources/Images (SVGs are converted to PNG at build time).</summary>
    public static string Icon(int? code, bool isDay = true) => code switch
    {
        0 or 1 => isDay ? "wx_clear_day.png" : "wx_clear_night.png",
        2 => isDay ? "wx_partly_cloudy.png" : "wx_partly_cloudy_night.png",
        3 => "wx_cloudy.png",
        45 or 48 => "wx_fog.png",
        51 or 53 or 55 or 56 or 57 => "wx_drizzle.png",
        61 or 63 or 65 or 66 or 67 or 80 or 81 or 82 => "wx_rain.png",
        71 or 73 or 75 or 77 or 85 or 86 => "wx_snow.png",
        95 or 96 or 99 => "wx_thunder.png",
        _ => "wx_cloudy.png",
    };

    public static bool IsThunder(int? code) => code is 95 or 96 or 99;

    public static bool IsSnowOrIce(int? code) => code is 56 or 57 or 66 or 67 or 71 or 73 or 75 or 77 or 85 or 86;

    public static bool IsWet(int? code) => code is >= 51 and <= 67 or >= 80 and <= 82 or >= 95;

    /// <summary>Top and bottom colours for the home page "hero" gradient.</summary>
    public static (Color Top, Color Bottom) Gradient(int? code, bool isDay)
    {
        if (!isDay)
            return (Color.FromArgb("#0F1B3D"), Color.FromArgb("#2E3A6B"));

        return code switch
        {
            0 or 1 => (Color.FromArgb("#1E88E5"), Color.FromArgb("#64B5F6")),
            2 => (Color.FromArgb("#3B78C2"), Color.FromArgb("#8FB4DE")),
            3 or 45 or 48 => (Color.FromArgb("#546E7A"), Color.FromArgb("#90A4AE")),
            _ when IsThunder(code) => (Color.FromArgb("#37254F"), Color.FromArgb("#5E4B7A")),
            _ when IsSnowOrIce(code) => (Color.FromArgb("#5C7A99"), Color.FromArgb("#B0C4DE")),
            _ when IsWet(code) => (Color.FromArgb("#36506B"), Color.FromArgb("#6B8BA6")),
            _ => (Color.FromArgb("#3B78C2"), Color.FromArgb("#8FB4DE")),
        };
    }
}

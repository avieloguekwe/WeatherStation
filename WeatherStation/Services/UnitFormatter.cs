using WeatherStation.Models;

namespace WeatherStation.Services;

/// <summary>
/// Converts the API's metric values into the units chosen in Settings and formats them.
/// Forecasts are always downloaded and cached in °C and km/h, so changing a unit
/// never needs a new download.
/// </summary>
public class UnitFormatter
{
    public const string Missing = "–";
    private readonly SettingsService _settings;

    public UnitFormatter(SettingsService settings)
    {
        _settings = settings;
    }

    private AppSettings S => _settings.Current;

    public static double CelsiusToFahrenheit(double c) => c * 9 / 5 + 32;

    public static double ConvertWind(double kmh, WindSpeedUnit unit) => unit switch
    {
        WindSpeedUnit.MilesPerHour => kmh / 1.609344,
        WindSpeedUnit.MetresPerSecond => kmh / 3.6,
        WindSpeedUnit.Knots => kmh / 1.852,
        _ => kmh,
    };

    public double? ToDisplayTemperature(double? celsius) =>
        celsius is null ? null : S.TemperatureUnit == TemperatureUnit.Fahrenheit ? CelsiusToFahrenheit(celsius.Value) : celsius;

    /// <summary>"12°" (or "54°" in Fahrenheit).</summary>
    public string Temperature(double? celsius)
    {
        var value = ToDisplayTemperature(celsius);
        return value is null ? Missing : $"{Math.Round(value.Value):0}°";
    }

    /// <summary>"12 °C" — used where the unit must be explicit.</summary>
    public string TemperatureWithUnit(double? celsius)
    {
        var value = ToDisplayTemperature(celsius);
        return value is null ? Missing : $"{Math.Round(value.Value):0} {TemperatureUnitSymbol}";
    }

    public string TemperatureUnitSymbol => S.TemperatureUnit == TemperatureUnit.Fahrenheit ? "°F" : "°C";

    /// <summary>Difference between two temperatures, in the chosen unit (no sign).</summary>
    public string TemperatureDifference(double celsiusDiff)
    {
        double diff = Math.Abs(S.TemperatureUnit == TemperatureUnit.Fahrenheit ? celsiusDiff * 9 / 5 : celsiusDiff);
        return $"{Math.Round(diff):0}°";
    }

    public string Wind(double? kmh)
    {
        if (kmh is null)
            return Missing;
        double value = ConvertWind(kmh.Value, S.WindUnit);
        return $"{Math.Round(value):0} {WindUnitSymbol}";
    }

    public string WindUnitSymbol => S.WindUnit switch
    {
        WindSpeedUnit.MilesPerHour => "mph",
        WindSpeedUnit.MetresPerSecond => "m/s",
        WindSpeedUnit.Knots => "kn",
        _ => "km/h",
    };

    public static string Percent(double? value) => value is null ? Missing : $"{Math.Round(value.Value):0}%";

    public static string Millimetres(double? value) => value is null ? Missing : $"{value.Value:0.#} mm";

    public static string CompassDirection(double? degrees)
    {
        if (degrees is null)
            return string.Empty;
        string[] points = ["N", "NE", "E", "SE", "S", "SW", "W", "NW"];
        int index = (int)Math.Round(((degrees.Value % 360) + 360) % 360 / 45.0) % 8;
        return points[index];
    }

    public static string DayLabel(DateOnly date, DateOnly today)
    {
        if (date == today) return "Today";
        if (date == today.AddDays(1)) return "Tomorrow";
        return date.ToString("ddd d MMM");
    }
}

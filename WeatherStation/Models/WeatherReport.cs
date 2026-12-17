namespace WeatherStation.Models;

/// <summary>
/// The app's own, tidied-up view of a forecast. It is built from the raw API response by
/// <see cref="Services.ForecastMapper"/> so that pages never deal with parallel JSON arrays.
/// All temperatures are °C and wind speeds km/h; conversion happens only when displaying.
/// </summary>
public class WeatherReport
{
    public required Location Location { get; init; }
    public DateTime RetrievedAtUtc { get; init; }
    public string? Timezone { get; init; }

    /// <summary>The local date and time at the location when the data was produced.</summary>
    public DateTime LocalTime { get; init; }

    public CurrentConditions? Current { get; init; }
    public IReadOnlyList<DayForecast> Days { get; init; } = [];
    public IReadOnlyList<HourPoint> NextHours { get; init; } = [];

    public DayForecast? GetDay(DateOnly date) => Days.FirstOrDefault(d => d.Date == date);

    public DayForecast? Today => Days.FirstOrDefault(d => d.Date == DateOnly.FromDateTime(LocalTime)) ?? Days.FirstOrDefault();
}

public class CurrentConditions
{
    public double? TemperatureC { get; init; }
    public double? FeelsLikeC { get; init; }
    public double? Humidity { get; init; }
    public double? PrecipitationMm { get; init; }
    public double? WindKmh { get; init; }
    public double? WindDirection { get; init; }
    public int? WeatherCode { get; init; }
    public bool IsDay { get; init; } = true;
}

public class DayForecast
{
    public DateOnly Date { get; init; }
    public int? WeatherCode { get; init; }
    public double? MaxC { get; init; }
    public double? MinC { get; init; }
    public double? PrecipitationProbability { get; init; }
    public double? PrecipitationMm { get; init; }
    public double? WindMaxKmh { get; init; }
    public double? UvIndex { get; init; }
    public TimeOnly? Sunrise { get; init; }
    public TimeOnly? Sunset { get; init; }
}

public class HourPoint
{
    public DateTime Time { get; init; }
    public double? TemperatureC { get; init; }
    public double? PrecipitationProbability { get; init; }
    public int? WeatherCode { get; init; }
}

using System.Globalization;
using WeatherStation.Models;
using WeatherStation.Models.Api;

namespace WeatherStation.Services;

/// <summary>
/// Turns Open-Meteo's "parallel arrays" format (one array per field, matched by index)
/// into lists of <see cref="DayForecast"/> and <see cref="HourPoint"/> objects.
/// Any array may be missing or shorter than the others, so every read goes through <see cref="At{T}"/>.
/// </summary>
public static class ForecastMapper
{
    public static WeatherReport ToReport(Location location, CachedForecast cached)
    {
        var raw = cached.Response ?? new ForecastResponse();
        DateTime localNow = GetLocalNow(raw);

        return new WeatherReport
        {
            Location = location,
            RetrievedAtUtc = cached.RetrievedAtUtc,
            Timezone = raw.Timezone,
            LocalTime = localNow,
            Current = MapCurrent(raw.Current),
            Days = MapDays(raw.Daily),
            NextHours = MapHours(raw.Hourly, localNow, 24),
        };
    }

    /// <summary>
    /// Local time at the place right now: UTC now + the location's UTC offset.
    /// Using "now" (not the download time) keeps "Today" correct when older cached data is shown.
    /// </summary>
    private static DateTime GetLocalNow(ForecastResponse raw) =>
        DateTime.SpecifyKind(DateTime.UtcNow.AddSeconds(raw.UtcOffsetSeconds), DateTimeKind.Unspecified);

    private static CurrentConditions? MapCurrent(CurrentBlock? c)
    {
        if (c is null)
            return null;

        return new CurrentConditions
        {
            TemperatureC = c.Temperature,
            FeelsLikeC = c.ApparentTemperature,
            Humidity = c.RelativeHumidity,
            PrecipitationMm = c.Precipitation,
            WindKmh = c.WindSpeed,
            WindDirection = c.WindDirection,
            WeatherCode = c.WeatherCode,
            IsDay = c.IsDay != 0, // missing (null) counts as day
        };
    }

    private static List<DayForecast> MapDays(DailyBlock? d)
    {
        var days = new List<DayForecast>();
        if (d?.Time is null)
            return days;

        for (int i = 0; i < d.Time.Count; i++)
        {
            if (!DateOnly.TryParseExact(d.Time[i], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                continue; // skip a day we cannot understand rather than failing the whole forecast

            days.Add(new DayForecast
            {
                Date = date,
                WeatherCode = At(d.WeatherCode, i),
                MaxC = At(d.TemperatureMax, i),
                MinC = At(d.TemperatureMin, i),
                PrecipitationProbability = At(d.PrecipitationProbabilityMax, i),
                PrecipitationMm = At(d.PrecipitationSum, i),
                WindMaxKmh = At(d.WindSpeedMax, i),
                UvIndex = At(d.UvIndexMax, i),
                Sunrise = ParseTime(AtRef(d.Sunrise, i)),
                Sunset = ParseTime(AtRef(d.Sunset, i)),
            });
        }
        return days;
    }

    private static List<HourPoint> MapHours(HourlyBlock? h, DateTime localNow, int count)
    {
        var hours = new List<HourPoint>();
        if (h?.Time is null)
            return hours;

        // Start from the current hour (e.g. 14:00 when it is 14:37).
        var startHour = new DateTime(localNow.Year, localNow.Month, localNow.Day, localNow.Hour, 0, 0);

        for (int i = 0; i < h.Time.Count && hours.Count < count; i++)
        {
            if (!DateTime.TryParseExact(h.Time[i], "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
                continue;
            if (time < startHour)
                continue;

            hours.Add(new HourPoint
            {
                Time = time,
                TemperatureC = At(h.Temperature, i),
                PrecipitationProbability = At(h.PrecipitationProbability, i),
                WeatherCode = At(h.WeatherCode, i),
            });
        }
        return hours;
    }

    /// <summary>Safe index into a list that may be null or too short.</summary>
    private static T? At<T>(List<T?>? list, int index) where T : struct =>
        list is not null && index < list.Count ? list[index] : null;

    private static string? AtRef(List<string>? list, int index) =>
        list is not null && index < list.Count ? list[index] : null;

    private static TimeOnly? ParseTime(string? isoDateTime) =>
        DateTime.TryParseExact(isoDateTime, "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)
            ? TimeOnly.FromDateTime(dt)
            : null;
}

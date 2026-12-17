using System.Text.Json.Serialization;

namespace WeatherStation.Models.Api;

// These classes mirror the JSON returned by https://api.open-meteo.com/v1/forecast.
// Every value is nullable because the API can leave fields out or return null
// inside the arrays (for example precipitation_probability_max far into the future).

public class ForecastResponse
{
    [JsonPropertyName("latitude")]
    public double Latitude { get; set; }

    [JsonPropertyName("longitude")]
    public double Longitude { get; set; }

    [JsonPropertyName("timezone")]
    public string? Timezone { get; set; }

    [JsonPropertyName("utc_offset_seconds")]
    public int UtcOffsetSeconds { get; set; }

    [JsonPropertyName("current")]
    public CurrentBlock? Current { get; set; }

    [JsonPropertyName("hourly")]
    public HourlyBlock? Hourly { get; set; }

    [JsonPropertyName("daily")]
    public DailyBlock? Daily { get; set; }
}

public class CurrentBlock
{
    [JsonPropertyName("time")]
    public string? Time { get; set; }

    [JsonPropertyName("temperature_2m")]
    public double? Temperature { get; set; }

    [JsonPropertyName("relative_humidity_2m")]
    public double? RelativeHumidity { get; set; }

    [JsonPropertyName("apparent_temperature")]
    public double? ApparentTemperature { get; set; }

    [JsonPropertyName("precipitation")]
    public double? Precipitation { get; set; }

    [JsonPropertyName("weather_code")]
    public int? WeatherCode { get; set; }

    [JsonPropertyName("wind_speed_10m")]
    public double? WindSpeed { get; set; }

    [JsonPropertyName("wind_direction_10m")]
    public double? WindDirection { get; set; }

    [JsonPropertyName("is_day")]
    public int? IsDay { get; set; }
}

public class HourlyBlock
{
    [JsonPropertyName("time")]
    public List<string>? Time { get; set; }

    [JsonPropertyName("temperature_2m")]
    public List<double?>? Temperature { get; set; }

    [JsonPropertyName("precipitation_probability")]
    public List<double?>? PrecipitationProbability { get; set; }

    [JsonPropertyName("weather_code")]
    public List<int?>? WeatherCode { get; set; }
}

public class DailyBlock
{
    [JsonPropertyName("time")]
    public List<string>? Time { get; set; }

    [JsonPropertyName("weather_code")]
    public List<int?>? WeatherCode { get; set; }

    [JsonPropertyName("temperature_2m_max")]
    public List<double?>? TemperatureMax { get; set; }

    [JsonPropertyName("temperature_2m_min")]
    public List<double?>? TemperatureMin { get; set; }

    [JsonPropertyName("precipitation_probability_max")]
    public List<double?>? PrecipitationProbabilityMax { get; set; }

    [JsonPropertyName("precipitation_sum")]
    public List<double?>? PrecipitationSum { get; set; }

    [JsonPropertyName("wind_speed_10m_max")]
    public List<double?>? WindSpeedMax { get; set; }

    [JsonPropertyName("uv_index_max")]
    public List<double?>? UvIndexMax { get; set; }

    [JsonPropertyName("sunrise")]
    public List<string>? Sunrise { get; set; }

    [JsonPropertyName("sunset")]
    public List<string>? Sunset { get; set; }
}

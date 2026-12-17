using WeatherStation.Models.Api;

namespace WeatherStation.Models;

/// <summary>
/// One entry in forecast_cache.json: the raw API response for a location plus the time
/// it was downloaded, so the app can decide whether it is fresh enough to reuse.
/// </summary>
public class CachedForecast
{
    public string LocationId { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public DateTime RetrievedAtUtc { get; set; }
    public ForecastResponse? Response { get; set; }

    public TimeSpan Age => DateTime.UtcNow - RetrievedAtUtc;
}

/// <summary>The whole cache file: location id → cached forecast.</summary>
public class ForecastCacheFile
{
    public Dictionary<string, CachedForecast> Entries { get; set; } = new();
}

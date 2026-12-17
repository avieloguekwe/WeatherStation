using System.Globalization;
using System.Net;
using System.Text.Json;
using WeatherStation.Models.Api;

namespace WeatherStation.Services;

/// <summary>Thrown with a message that is safe to show the user.</summary>
public class WeatherServiceException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Talks to the two Open-Meteo endpoints (no API key needed). Every call is asynchronous so
/// the UI thread is never blocked, and every failure is turned into a <see cref="WeatherServiceException"/>.
/// Caching is NOT done here; see <see cref="ForecastService"/>.
/// </summary>
public class WeatherApiService
{
    private const string ForecastUrl = "https://api.open-meteo.com/v1/forecast";
    private const string GeocodingUrl = "https://geocoding-api.open-meteo.com/v1/search";

    // 14 days covers the activity planner; the home page shows 7 or 14 depending on settings.
    public const int DaysRequested = 14;

    private readonly HttpClient _http;

    public WeatherApiService(HttpClient http)
    {
        _http = http;
    }

    public static string BuildForecastUrl(double latitude, double longitude)
    {
        // InvariantCulture matters: on a PC set to e.g. German, 53.35 would otherwise become "53,35".
        string lat = latitude.ToString("0.####", CultureInfo.InvariantCulture);
        string lon = longitude.ToString("0.####", CultureInfo.InvariantCulture);

        return $"{ForecastUrl}?latitude={lat}&longitude={lon}"
             + "&current=temperature_2m,relative_humidity_2m,apparent_temperature,precipitation,weather_code,wind_speed_10m,wind_direction_10m,is_day"
             + "&hourly=temperature_2m,precipitation_probability,weather_code"
             + "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,precipitation_sum,wind_speed_10m_max,uv_index_max,sunrise,sunset"
             + $"&forecast_days={DaysRequested}&timezone=auto";
    }

    public async Task<ForecastResponse> GetForecastAsync(double latitude, double longitude, CancellationToken cancellationToken = default)
    {
        var response = await GetJsonAsync<ForecastResponse>(BuildForecastUrl(latitude, longitude), cancellationToken);
        if (response.Daily?.Time is null || response.Daily.Time.Count == 0)
            throw new WeatherServiceException("The weather service returned no forecast for this location.");
        return response;
    }

    public async Task<IReadOnlyList<GeocodingResult>> SearchPlacesAsync(string name, CancellationToken cancellationToken = default)
    {
        string url = $"{GeocodingUrl}?name={Uri.EscapeDataString(name.Trim())}&count=10&language=en&format=json";
        var response = await GetJsonAsync<GeocodingResponse>(url, cancellationToken);

        // Leave out results that have no name rather than showing blank rows.
        return response.Results?.Where(r => !string.IsNullOrWhiteSpace(r.Name)).ToList()
               ?? (IReadOnlyList<GeocodingResult>)[];
    }

    private async Task<T> GetJsonAsync<T>(string url, CancellationToken cancellationToken)
    {
        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
            throw new WeatherServiceException("You appear to be offline.");

        try
        {
            using var response = await _http.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
                throw new WeatherServiceException(DescribeStatus(response.StatusCode));

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var data = await JsonSerializer.DeserializeAsync<T>(stream, JsonFileStore.Options, cancellationToken);
            return data ?? throw new WeatherServiceException("The weather service sent an empty reply.");
        }
        catch (WeatherServiceException)
        {
            throw;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient reports its own timeout as a cancellation.
            throw new WeatherServiceException("The weather service took too long to reply.");
        }
        catch (HttpRequestException ex)
        {
            throw new WeatherServiceException("Could not reach the weather service. Check your connection.", ex);
        }
        catch (JsonException ex)
        {
            throw new WeatherServiceException("The weather service sent data the app could not read.", ex);
        }
    }

    private static string DescribeStatus(HttpStatusCode code) => code switch
    {
        HttpStatusCode.TooManyRequests => "The weather service is busy (too many requests). Please try again later.",
        HttpStatusCode.BadRequest => "The weather service rejected the request.",
        >= HttpStatusCode.InternalServerError => "The weather service is having problems right now.",
        _ => $"The weather service returned an error ({(int)code}).",
    };
}

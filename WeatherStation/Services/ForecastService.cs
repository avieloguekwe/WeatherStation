using System.Diagnostics;
using WeatherStation.Models;

namespace WeatherStation.Services;

/// <summary>What a page gets back when it asks for a forecast.</summary>
public class ForecastResult
{
    public WeatherReport? Report { get; init; }

    /// <summary>True when the data came from forecast_cache.json rather than a new download.</summary>
    public bool FromCache { get; init; }

    /// <summary>True when a refresh was needed but failed, so older cached data is being shown.</summary>
    public bool IsStale { get; init; }

    /// <summary>Message for the user when something went wrong (may be set even when Report is not null).</summary>
    public string? ErrorMessage { get; init; }

    public bool HasData => Report is not null;
}

/// <summary>
/// The only class pages use to get weather. It decides whether to reuse the cache or call the API:
///  1. If a cached forecast is younger than the "refresh interval" setting → use it (no network).
///  2. Otherwise download a new one and save it with the time it was retrieved.
///  3. If the download fails → fall back to the cache (even if old) and explain why.
/// It also stops two pages downloading the same location at the same time.
/// </summary>
public class ForecastService
{
    private const string CacheFile = "forecast_cache.json";

    // Even a manual refresh is ignored if the data is younger than this, to respect the free API.
    private static readonly TimeSpan MinimumRefreshGap = TimeSpan.FromMinutes(1);

    // Cached forecasts older than this are useless and are dropped when saving.
    private static readonly TimeSpan MaxCacheAge = TimeSpan.FromDays(7);

    private readonly WeatherApiService _api;
    private readonly JsonFileStore _store;
    private readonly SettingsService _settings;

    private readonly SemaphoreSlim _loadLock = new(1, 1);
    private readonly Dictionary<string, Task<ForecastResult>> _inFlight = new();
    private ForecastCacheFile _cache = new();
    private bool _loaded;

    public ForecastService(WeatherApiService api, JsonFileStore store, SettingsService settings)
    {
        _api = api;
        _store = store;
        _settings = settings;
    }

    /// <summary>Raised (on the UI thread) whenever a new forecast has been downloaded.</summary>
    public event EventHandler<string>? ForecastUpdated;

    public async Task EnsureLoadedAsync()
    {
        if (_loaded)
            return;

        await _loadLock.WaitAsync();
        try
        {
            if (_loaded)
                return;
            _cache = await _store.LoadAsync<ForecastCacheFile>(CacheFile);
            _cache.Entries ??= new();
            _loaded = true;
        }
        finally
        {
            _loadLock.Release();
        }
    }

    /// <summary>Returns cached data only (never calls the API). Used for list summaries.</summary>
    public WeatherReport? GetCachedReport(Location location)
    {
        var entry = GetUsableCacheEntry(location);
        return entry is null ? null : ForecastMapper.ToReport(location, entry);
    }

    public DateTime? GetRetrievedTime(Location location) => GetUsableCacheEntry(location)?.RetrievedAtUtc;

    public Task<ForecastResult> GetForecastAsync(Location location, bool forceRefresh = false)
    {
        // If the same location is already downloading, share that task instead of starting another.
        lock (_inFlight)
        {
            if (_inFlight.TryGetValue(location.Id, out var running))
                return running;

            var task = LoadForecastAsync(location, forceRefresh);
            _inFlight[location.Id] = task;
            _ = task.ContinueWith(_ =>
            {
                lock (_inFlight)
                    _inFlight.Remove(location.Id);
            }, TaskScheduler.Default);
            return task;
        }
    }

    public async Task ClearCacheAsync()
    {
        await EnsureLoadedAsync();
        _cache = new ForecastCacheFile();
        await _store.DeleteAsync(CacheFile);
    }

    public int CachedLocationCount => _cache.Entries.Count;

    private async Task<ForecastResult> LoadForecastAsync(Location location, bool forceRefresh)
    {
        await EnsureLoadedAsync();

        var cached = GetUsableCacheEntry(location);
        var maxAge = TimeSpan.FromMinutes(_settings.Current.RefreshIntervalMinutes);

        bool cacheIsFresh = cached is not null && cached.Age < maxAge;
        bool tooSoonToRefresh = cached is not null && cached.Age < MinimumRefreshGap;

        if (cached is not null && (tooSoonToRefresh || (cacheIsFresh && !forceRefresh)))
            return new ForecastResult { Report = ForecastMapper.ToReport(location, cached), FromCache = true };

        try
        {
            var response = await _api.GetForecastAsync(location.Latitude, location.Longitude);
            var entry = new CachedForecast
            {
                LocationId = location.Id,
                Latitude = location.Latitude,
                Longitude = location.Longitude,
                RetrievedAtUtc = DateTime.UtcNow,
                Response = response,
            };

            _cache.Entries[location.Id] = entry;
            await SaveCacheAsync();
            MainThread.BeginInvokeOnMainThread(() => ForecastUpdated?.Invoke(this, location.Id));

            return new ForecastResult { Report = ForecastMapper.ToReport(location, entry) };
        }
        catch (WeatherServiceException ex)
        {
            Debug.WriteLine($"[ForecastService] {location.Name}: {ex.Message}");

            if (cached is not null)
            {
                return new ForecastResult
                {
                    Report = ForecastMapper.ToReport(location, cached),
                    FromCache = true,
                    IsStale = true,
                    ErrorMessage = $"{ex.Message} Showing saved data from {Describe(cached.RetrievedAtUtc)}.",
                };
            }

            return new ForecastResult { ErrorMessage = ex.Message };
        }
    }

    /// <summary>A cache entry is only usable if it is for the same coordinates and has data in it.</summary>
    private CachedForecast? GetUsableCacheEntry(Location location)
    {
        if (!_cache.Entries.TryGetValue(location.Id, out var entry) || entry?.Response is null)
            return null;

        bool sameSpot = Math.Abs(entry.Latitude - location.Latitude) < 0.01 &&
                        Math.Abs(entry.Longitude - location.Longitude) < 0.01;
        return sameSpot ? entry : null;
    }

    private async Task SaveCacheAsync()
    {
        foreach (var key in _cache.Entries.Where(e => e.Value is null || e.Value.Age > MaxCacheAge).Select(e => e.Key).ToList())
            _cache.Entries.Remove(key);

        await _store.SaveAsync(CacheFile, _cache);
    }

    public static string Describe(DateTime utc)
    {
        var age = DateTime.UtcNow - utc;
        if (age < TimeSpan.FromMinutes(1)) return "just now";
        if (age < TimeSpan.FromHours(1)) return $"{(int)age.TotalMinutes} min ago";
        if (age < TimeSpan.FromDays(1)) return $"{(int)age.TotalHours} h ago";
        return utc.ToLocalTime().ToString("ddd d MMM, HH:mm");
    }
}

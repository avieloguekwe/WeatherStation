using WeatherStation.Models;
using WeatherStation.Models.Api;

namespace WeatherStation.Services;

/// <summary>
/// Knows every place (built-in + user-added), which one is currently selected, the favourites,
/// the recently viewed list and each place's custom photo. Saves all of that to userdata.json.
/// </summary>
public class LocationService
{
    public const int MaxRecents = 6;
    private const string FileName = "userdata.json";

    private readonly JsonFileStore _store;
    private readonly SettingsService _settings;
    private readonly ImageStorageService _images;
    private UserData _data = new();
    private Task? _loadTask;

    public LocationService(JsonFileStore store, SettingsService settings, ImageStorageService images)
    {
        _store = store;
        _settings = settings;
        _images = images;
    }

    public Location Current { get; private set; } = LocationCatalog.BuiltIn[0];

    /// <summary>Raised when the selected location changes.</summary>
    public event EventHandler? CurrentChanged;

    /// <summary>Raised when favourites, recents, custom places or photos change.</summary>
    public event EventHandler? DataChanged;

    /// <summary>Loads userdata.json once; every page awaits this before using the service.</summary>
    public Task EnsureLoadedAsync() => _loadTask ??= LoadAsync();

    private async Task LoadAsync()
    {
        _data = await _store.LoadAsync<UserData>(FileName);

        // Repair anything a damaged or hand-edited file could contain.
        _data.FavouriteIds ??= new();
        _data.RecentIds ??= new();
        _data.CustomLocations ??= new();
        _data.LocationImages ??= new();
        _data.CustomLocations.RemoveAll(l => l is null || string.IsNullOrWhiteSpace(l.Id) || string.IsNullOrWhiteSpace(l.Name));
        _data.FavouriteIds = _data.FavouriteIds.Where(id => Find(id) is not null).Distinct().ToList();
        _data.RecentIds = _data.RecentIds.Where(id => Find(id) is not null).Distinct().Take(MaxRecents).ToList();

        // Start-up location: the "default location" setting, otherwise the last one viewed.
        Current = Find(_settings.Current.DefaultLocationId)
                  ?? Find(_data.LastLocationId)
                  ?? Find(LocationCatalog.DefaultLocationId)!;
    }

    public IReadOnlyList<Location> AllLocations =>
        LocationCatalog.BuiltIn.Concat(_data.CustomLocations).ToList();

    public IReadOnlyList<Location> CustomLocations => _data.CustomLocations;

    public IReadOnlyList<Location> Favourites =>
        _data.FavouriteIds.Select(Find).OfType<Location>().ToList();

    public IReadOnlyList<Location> Recents =>
        _data.RecentIds.Select(Find).OfType<Location>().ToList();

    public Location? Find(string? id) =>
        string.IsNullOrEmpty(id) ? null : AllLocations.FirstOrDefault(l => l.Id == id);

    public bool IsFavourite(string id) => _data.FavouriteIds.Contains(id);

    /// <summary>Makes a location the current one and records it as recently viewed.</summary>
    public async Task SelectAsync(Location location)
    {
        Current = location;
        _data.LastLocationId = location.Id;
        _data.RecentIds.Remove(location.Id);
        _data.RecentIds.Insert(0, location.Id);
        if (_data.RecentIds.Count > MaxRecents)
            _data.RecentIds.RemoveRange(MaxRecents, _data.RecentIds.Count - MaxRecents);

        CurrentChanged?.Invoke(this, EventArgs.Empty);
        DataChanged?.Invoke(this, EventArgs.Empty);
        await SaveAsync();
    }

    /// <returns>True if the location is now a favourite.</returns>
    public async Task<bool> ToggleFavouriteAsync(string id)
    {
        bool nowFavourite;
        if (_data.FavouriteIds.Remove(id))
        {
            nowFavourite = false;
        }
        else
        {
            _data.FavouriteIds.Add(id);
            nowFavourite = true;
        }

        DataChanged?.Invoke(this, EventArgs.Empty);
        await SaveAsync();
        return nowFavourite;
    }

    public async Task ClearRecentsAsync()
    {
        _data.RecentIds.Clear();
        DataChanged?.Invoke(this, EventArgs.Empty);
        await SaveAsync();
    }

    /// <summary>Adds a place from the worldwide search (or returns the existing one).</summary>
    public async Task<Location> AddCustomAsync(GeocodingResult result)
    {
        string id = $"geo-{result.Id}";
        var existing = Find(id);
        if (existing is not null)
            return existing;

        var location = new Location
        {
            Id = id,
            Name = result.Name ?? "Unnamed place",
            Country = result.Country ?? string.Empty,
            Region = result.Admin1,
            Latitude = result.Latitude,
            Longitude = result.Longitude,
            IsCustom = true,
        };
        _data.CustomLocations.Add(location);
        DataChanged?.Invoke(this, EventArgs.Empty);
        await SaveAsync();
        return location;
    }

    public async Task RemoveCustomAsync(Location location)
    {
        if (!location.IsCustom)
            return;

        _data.CustomLocations.RemoveAll(l => l.Id == location.Id);
        _data.FavouriteIds.Remove(location.Id);
        _data.RecentIds.Remove(location.Id);
        await RemoveImageInternalAsync(location.Id);

        if (Current.Id == location.Id)
        {
            Current = Find(LocationCatalog.DefaultLocationId)!;
            _data.LastLocationId = Current.Id;
            CurrentChanged?.Invoke(this, EventArgs.Empty);
        }

        DataChanged?.Invoke(this, EventArgs.Empty);
        await SaveAsync();
    }

    // ---------- custom photos (FilePicker) ----------

    /// <summary>Path of the photo for a location, or null if none was chosen or the file has gone missing.</summary>
    public string? GetImagePath(string locationId)
    {
        if (!_data.LocationImages.TryGetValue(locationId, out var path))
            return null;
        return File.Exists(path) ? path : null;
    }

    /// <summary>Copies the picked file into app storage and remembers it for the location.</summary>
    public async Task SetImageAsync(string locationId, FileResult picked)
    {
        string newPath = await _images.SaveCopyAsync(picked, $"place-{locationId}");
        await RemoveImageInternalAsync(locationId);
        _data.LocationImages[locationId] = newPath;
        DataChanged?.Invoke(this, EventArgs.Empty);
        await SaveAsync();
    }

    public async Task RemoveImageAsync(string locationId)
    {
        await RemoveImageInternalAsync(locationId);
        DataChanged?.Invoke(this, EventArgs.Empty);
        await SaveAsync();
    }

    private Task RemoveImageInternalAsync(string locationId)
    {
        if (_data.LocationImages.Remove(locationId, out var oldPath))
            _images.TryDelete(oldPath);
        return Task.CompletedTask;
    }

    private Task<bool> SaveAsync() => _store.SaveAsync(FileName, _data);
}

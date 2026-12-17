using System.Collections.ObjectModel;
using System.Windows.Input;
using WeatherStation.Models;
using WeatherStation.Models.Api;
using WeatherStation.Services;

namespace WeatherStation.ViewModels;

/// <summary>
/// The "Places" tab: favourites, recently viewed, the built-in list and the user's own places.
/// Typing filters the local list instantly (no network). The worldwide search only calls the
/// geocoding API when the button / Enter is pressed, and repeated searches are answered from memory.
/// </summary>
public class PlacesViewModel : BaseViewModel
{
    private readonly LocationService _locations;
    private readonly ForecastService _forecasts;
    private readonly WeatherApiService _api;
    private readonly UnitFormatter _units;

    // Worldwide search results already fetched this session (query → results).
    private readonly Dictionary<string, IReadOnlyList<GeocodingResult>> _searchCache = new(StringComparer.OrdinalIgnoreCase);

    private bool _initialised;
    private string _searchText = string.Empty;
    private string? _worldMessage;
    private bool _isSearchingWorld;

    public PlacesViewModel(LocationService locations, ForecastService forecasts, WeatherApiService api, UnitFormatter units)
    {
        _locations = locations;
        _forecasts = forecasts;
        _api = api;
        _units = units;

        SelectCommand = new AsyncCommand<LocationItem>(SelectAsync);
        ToggleFavouriteCommand = new AsyncCommand<LocationItem>(ToggleFavouriteAsync);
        SearchWorldCommand = new AsyncCommand(SearchWorldAsync);
        AddWorldResultCommand = new AsyncCommand<LocationItem>(AddWorldResultAsync);
        RemoveCustomCommand = new AsyncCommand<LocationItem>(RemoveCustomAsync);
        ClearRecentsCommand = new AsyncCommand(_locations.ClearRecentsAsync);
        ClearSearchCommand = new Command(() => SearchText = string.Empty);
    }

    public ObservableCollection<LocationGroup> Groups { get; } = new();
    public ObservableCollection<LocationItem> WorldResults { get; } = new();

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value ?? string.Empty))
            {
                Rebuild();
                if (string.IsNullOrWhiteSpace(_searchText))
                {
                    WorldResults.Clear();
                    WorldMessage = null;
                }
            }
        }
    }

    public string? WorldMessage
    {
        get => _worldMessage;
        private set
        {
            if (SetProperty(ref _worldMessage, value))
                OnPropertyChanged(nameof(HasWorldMessage));
        }
    }

    public bool HasWorldMessage => !string.IsNullOrEmpty(WorldMessage);

    public bool IsSearchingWorld { get => _isSearchingWorld; private set => SetProperty(ref _isSearchingWorld, value); }

    public ICommand SelectCommand { get; }
    public ICommand ToggleFavouriteCommand { get; }
    public ICommand SearchWorldCommand { get; }
    public ICommand AddWorldResultCommand { get; }
    public ICommand RemoveCustomCommand { get; }
    public ICommand ClearRecentsCommand { get; }
    public ICommand ClearSearchCommand { get; }

    public async Task OnAppearingAsync()
    {
        if (!_initialised)
        {
            _initialised = true;
            await Task.WhenAll(_locations.EnsureLoadedAsync(), _forecasts.EnsureLoadedAsync());
            _locations.DataChanged += (_, _) => Rebuild();
            _forecasts.ForecastUpdated += (_, _) => Rebuild();
        }
        Rebuild();
    }

    /// <summary>Rebuilds the grouped list from the current data and search text.</summary>
    private void Rebuild()
    {
        string filter = SearchText.Trim();
        bool searching = filter.Length > 0;

        bool Matches(Location l) =>
            !searching ||
            l.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase) ||
            l.Country.Contains(filter, StringComparison.CurrentCultureIgnoreCase) ||
            (l.Region?.Contains(filter, StringComparison.CurrentCultureIgnoreCase) ?? false);

        var groups = new List<LocationGroup>();

        if (searching)
        {
            var matches = _locations.AllLocations.Where(Matches).Select(ToItem).ToList();
            groups.Add(new LocationGroup(matches.Count == 0 ? "No saved places match" : "Matching places", matches));
        }
        else
        {
            var favourites = _locations.Favourites.Select(ToItem).ToList();
            if (favourites.Count > 0)
                groups.Add(new LocationGroup("★ Favourites", favourites));

            var recents = _locations.Recents.Select(ToItem).ToList();
            if (recents.Count > 0)
                groups.Add(new LocationGroup("Recently viewed", recents));

            var custom = _locations.CustomLocations.Select(ToItem).ToList();
            if (custom.Count > 0)
                groups.Add(new LocationGroup("My places", custom));

            groups.Add(new LocationGroup("Ireland", LocationCatalog.BuiltIn.Where(l => l.IsIrish).Select(ToItem)));
            groups.Add(new LocationGroup("Around the world", LocationCatalog.BuiltIn.Where(l => !l.IsIrish).Select(ToItem)));
        }

        Groups.Clear();
        foreach (var group in groups)
            Groups.Add(group);
    }

    private LocationItem ToItem(Location location)
    {
        // Summary comes from the cache only: building this list never calls the API.
        var cached = _forecasts.GetCachedReport(location);
        string summary = cached?.Current is null
            ? "Tap to view the forecast"
            : $"{_units.Temperature(cached.Current.TemperatureC)} · {WeatherCodes.Describe(cached.Current.WeatherCode)}";
        string icon = cached?.Current is null
            ? "tab_places.png"
            : WeatherCodes.Icon(cached.Current.WeatherCode, cached.Current.IsDay);

        return new LocationItem(location, _locations.IsFavourite(location.Id), location.Id == _locations.Current.Id, summary, icon);
    }

    private async Task SelectAsync(LocationItem item)
    {
        await _locations.SelectAsync(item.Location);
        await Shell.Current.GoToAsync(Routes.Today);
    }

    private async Task ToggleFavouriteAsync(LocationItem item)
    {
        item.IsFavourite = await _locations.ToggleFavouriteAsync(item.Location.Id);
    }

    private async Task SearchWorldAsync()
    {
        string query = SearchText.Trim();
        if (query.Length < 2)
        {
            WorldMessage = "Type at least two letters of a town or city, then search.";
            return;
        }

        IsSearchingWorld = true;
        WorldMessage = null;
        try
        {
            if (!_searchCache.TryGetValue(query, out var results))
            {
                results = await _api.SearchPlacesAsync(query);
                _searchCache[query] = results;
            }

            WorldResults.Clear();
            foreach (var result in results)
                WorldResults.Add(new LocationItem(result));

            if (results.Count == 0)
                WorldMessage = $"No places called \"{query}\" were found.";
        }
        catch (WeatherServiceException ex)
        {
            WorldMessage = ex.Message;
        }
        finally
        {
            IsSearchingWorld = false;
        }
    }

    private async Task AddWorldResultAsync(LocationItem item)
    {
        if (item.SearchResult is null)
            return;

        var location = await _locations.AddCustomAsync(item.SearchResult);
        WorldResults.Clear();
        SearchText = string.Empty;
        await _locations.SelectAsync(location);
        await Shell.Current.GoToAsync(Routes.Today);
    }

    private async Task RemoveCustomAsync(LocationItem item)
    {
        bool confirm = await Shell.Current.DisplayAlertAsync("Remove place",
            $"Remove {item.Name} from your places? Its photo will be deleted too.", "Remove", "Cancel");
        if (confirm)
            await _locations.RemoveCustomAsync(item.Location);
    }
}

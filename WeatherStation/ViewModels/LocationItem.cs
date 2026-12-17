using System.Collections.ObjectModel;
using WeatherStation.Models;
using WeatherStation.Models.Api;

namespace WeatherStation.ViewModels;

/// <summary>A place shown in a list, with its favourite state and a weather summary from the cache.</summary>
public class LocationItem : ObservableObject
{
    private bool _isFavourite;

    public LocationItem(Location location, bool isFavourite, bool isCurrent, string summary, string icon)
    {
        Location = location;
        _isFavourite = isFavourite;
        IsCurrent = isCurrent;
        Summary = summary;
        Icon = icon;
    }

    /// <summary>Used for worldwide search results that are not saved yet.</summary>
    public LocationItem(GeocodingResult result)
    {
        SearchResult = result;
        Location = new Location
        {
            Id = $"geo-{result.Id}",
            Name = result.Name ?? "Unnamed place",
            Country = result.Country ?? string.Empty,
            Region = result.Admin1,
            Latitude = result.Latitude,
            Longitude = result.Longitude,
            IsCustom = true,
        };
        Summary = result.Population is > 0 ? $"Population {result.Population:N0}" : string.Empty;
        Icon = "tab_places.png";
    }

    public Location Location { get; }
    public GeocodingResult? SearchResult { get; }
    public string Name => Location.Name;
    public string Subtitle => Location.Subtitle;
    public string Summary { get; }
    public string Icon { get; }
    public bool IsCurrent { get; }
    public bool IsCustom => Location.IsCustom && SearchResult is null;

    public bool IsFavourite
    {
        get => _isFavourite;
        set
        {
            if (SetProperty(ref _isFavourite, value))
                OnPropertyChanged(nameof(StarGlyph));
        }
    }

    public string StarGlyph => IsFavourite ? "★" : "☆";
}

/// <summary>A titled group of places for the grouped CollectionView.</summary>
public class LocationGroup(string title, IEnumerable<LocationItem> items) : ObservableCollection<LocationItem>(items)
{
    public string Title { get; } = title;
}

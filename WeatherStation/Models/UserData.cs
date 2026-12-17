namespace WeatherStation.Models;

/// <summary>
/// Everything about places that the user has chosen, saved to userdata.json.
/// Settings live separately in settings.json and activities in activities.json.
/// </summary>
public class UserData
{
    public List<string> FavouriteIds { get; set; } = new();

    /// <summary>Most recent first, capped at <see cref="Services.LocationService.MaxRecents"/>.</summary>
    public List<string> RecentIds { get; set; } = new();

    public string? LastLocationId { get; set; }

    /// <summary>Places added from the worldwide search.</summary>
    public List<Location> CustomLocations { get; set; } = new();

    /// <summary>Location id → full path of the photo the user picked for it.</summary>
    public Dictionary<string, string> LocationImages { get; set; } = new();
}

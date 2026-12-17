using System.Text.Json.Serialization;

namespace WeatherStation.Models;

/// <summary>
/// A place the user can view weather for. Built-in places come from <see cref="LocationCatalog"/>;
/// places found with the worldwide search are saved in <see cref="UserData.CustomLocations"/>.
/// </summary>
public class Location
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public string? Region { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }

    /// <summary>True for places the user added through the worldwide search.</summary>
    public bool IsCustom { get; set; }

    /// <summary>True for Irish places in the built-in catalogue (used to group the list).</summary>
    public bool IsIrish { get; set; }

    [JsonIgnore]
    public string DisplayName => string.IsNullOrWhiteSpace(Country) ? Name : $"{Name}, {Country}";

    [JsonIgnore]
    public string Subtitle => string.IsNullOrWhiteSpace(Region) ? Country : $"{Region}, {Country}";

    // Pickers show ToString() when no ItemDisplayBinding is set.
    public override string ToString() => DisplayName;
}

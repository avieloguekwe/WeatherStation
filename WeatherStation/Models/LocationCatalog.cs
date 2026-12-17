namespace WeatherStation.Models;

/// <summary>
/// The fixed list of places that ship with the app. Coordinates were taken from the
/// Open-Meteo geocoding search, rounded to two decimal places.
/// </summary>
public static class LocationCatalog
{
    public const string DefaultLocationId = "dublin";

    public static IReadOnlyList<Location> BuiltIn { get; } = new List<Location>
    {
        // Ireland
        Irish("dublin", "Dublin", "Leinster", 53.35, -6.26),
        Irish("cork", "Cork", "Munster", 51.90, -8.47),
        Irish("galway", "Galway", "Connacht", 53.27, -9.05),
        Irish("limerick", "Limerick", "Munster", 52.66, -8.63),
        Irish("waterford", "Waterford", "Munster", 52.26, -7.11),
        Irish("kilkenny", "Kilkenny", "Leinster", 52.65, -7.25),
        Irish("sligo", "Sligo", "Connacht", 54.27, -8.47),
        Irish("killarney", "Killarney", "Munster", 52.06, -9.50),
        Irish("letterkenny", "Letterkenny", "Ulster", 54.95, -7.73),
        Irish("athlone", "Athlone", "Leinster", 53.42, -7.94),
        new Location { Id = "belfast", Name = "Belfast", Country = "United Kingdom", Region = "Northern Ireland", Latitude = 54.60, Longitude = -5.93, IsIrish = true },

        // International
        World("london", "London", "United Kingdom", "England", 51.51, -0.13),
        World("paris", "Paris", "France", "Île-de-France", 48.85, 2.35),
        World("madrid", "Madrid", "Spain", "Madrid", 40.42, -3.70),
        World("barcelona", "Barcelona", "Spain", "Catalonia", 41.39, 2.17),
        World("lisbon", "Lisbon", "Portugal", "Lisbon", 38.72, -9.14),
        World("rome", "Rome", "Italy", "Lazio", 41.89, 12.51),
        World("berlin", "Berlin", "Germany", "Berlin", 52.52, 13.41),
        World("amsterdam", "Amsterdam", "Netherlands", "North Holland", 52.37, 4.89),
        World("reykjavik", "Reykjavík", "Iceland", "Capital Region", 64.14, -21.90),
        World("newyork", "New York", "United States", "New York", 40.71, -74.01),
        World("dubai", "Dubai", "United Arab Emirates", "Dubai", 25.08, 55.31),
        World("tokyo", "Tokyo", "Japan", "Tokyo", 35.69, 139.69),
        World("sydney", "Sydney", "Australia", "New South Wales", -33.87, 151.21),
        World("capetown", "Cape Town", "South Africa", "Western Cape", -33.93, 18.42),
    };

    private static Location Irish(string id, string name, string province, double lat, double lon) =>
        new() { Id = id, Name = name, Country = "Ireland", Region = province, Latitude = lat, Longitude = lon, IsIrish = true };

    private static Location World(string id, string name, string country, string region, double lat, double lon) =>
        new() { Id = id, Name = name, Country = country, Region = region, Latitude = lat, Longitude = lon };
}

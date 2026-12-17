namespace WeatherStation;

/// <summary>Shell route names in one place, so a typo cannot break navigation.</summary>
public static class Routes
{
    // Tabs (absolute routes start with //)
    public const string Today = "//today";
    public const string Places = "//places";
    public const string Compare = "//compare";
    public const string Planner = "//planner";
    public const string Settings = "//settings";

    // Pages pushed on top of a tab
    public const string ActivityEdit = "activity";
}

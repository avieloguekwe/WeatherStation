using WeatherStation.Models;
using WeatherStation.Services;

namespace WeatherStation.ViewModels;

/// <summary>One row of the daily forecast list. Tapping it expands extra details.</summary>
public class DayItem : ObservableObject
{
    private bool _isExpanded;

    public DayItem(DayForecast day, DateOnly today, UnitFormatter units)
    {
        Day = day;
        DayLabel = UnitFormatter.DayLabel(day.Date, today);
        Icon = WeatherCodes.Icon(day.WeatherCode);
        Description = WeatherCodes.Describe(day.WeatherCode);
        High = units.Temperature(day.MaxC);
        Low = units.Temperature(day.MinC);
        RainChance = UnitFormatter.Percent(day.PrecipitationProbability);
        Wind = units.Wind(day.WindMaxKmh);
        Rainfall = UnitFormatter.Millimetres(day.PrecipitationMm);
        Uv = day.UvIndex is null ? UnitFormatter.Missing : $"{day.UvIndex:0}";
        Sun = day.Sunrise is null || day.Sunset is null
            ? UnitFormatter.Missing
            : $"{day.Sunrise:HH\\:mm} – {day.Sunset:HH\\:mm}";
        IsRainy = (day.PrecipitationProbability ?? 0) >= 50;
    }

    public DayForecast Day { get; }
    public string DayLabel { get; }
    public string Icon { get; }
    public string Description { get; }
    public string High { get; }
    public string Low { get; }
    public string RainChance { get; }
    public string Wind { get; }
    public string Rainfall { get; }
    public string Uv { get; }
    public string Sun { get; }
    public bool IsRainy { get; }

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (SetProperty(ref _isExpanded, value))
                OnPropertyChanged(nameof(Chevron));
        }
    }

    public string Chevron => IsExpanded ? "▴" : "▾";
}

using WeatherStation.Models;
using WeatherStation.Services;

namespace WeatherStation.ViewModels;

/// <summary>Name and emoji for each <see cref="ActivityKind"/>, used by pickers and lists.</summary>
public record KindOption(ActivityKind Kind, string Name, string Emoji)
{
    public static IReadOnlyList<KindOption> All { get; } = new KindOption[]
    {
        new(ActivityKind.Walk, "Walk", "🚶"),
        new(ActivityKind.Run, "Run", "🏃"),
        new(ActivityKind.Cycling, "Cycling", "🚴"),
        new(ActivityKind.Hike, "Hike", "🥾"),
        new(ActivityKind.Picnic, "Picnic", "🧺"),
        new(ActivityKind.Beach, "Beach", "🏖"),
        new(ActivityKind.Sport, "Outdoor sport", "⚽"),
        new(ActivityKind.Indoor, "Indoor", "🏠"),
        new(ActivityKind.Other, "Other", "📌"),
    };

    public static KindOption For(ActivityKind kind) => All.FirstOrDefault(k => k.Kind == kind) ?? All[^1];

    public override string ToString() => $"{Emoji}  {Name}";
}

/// <summary>Colours for the Good / Check / Poor badge.</summary>
public static class SuitabilityColors
{
    public static Color For(SuitabilityLevel level) => level switch
    {
        SuitabilityLevel.Good => Color.FromArgb("#1F9D55"),
        SuitabilityLevel.Fair => Color.FromArgb("#D98200"),
        SuitabilityLevel.Poor => Color.FromArgb("#D93A3A"),
        _ => Color.FromArgb("#7A869A"),
    };
}

/// <summary>One planned activity in the planner list, with its forecast and verdict.</summary>
public class ActivityItem
{
    public ActivityItem(PlannedActivity activity, Location? location, WeatherReport? report, AppSettings settings, UnitFormatter units)
    {
        Activity = activity;
        var kind = KindOption.For(activity.Kind);
        KindEmoji = kind.Emoji;
        KindName = kind.Name;
        LocationName = location?.Name ?? "Unknown place";

        var today = DateOnly.FromDateTime(DateTime.Today);
        int daysAway = activity.Day.DayNumber - today.DayNumber;
        string when = daysAway switch
        {
            0 => "today",
            1 => "tomorrow",
            > 1 => $"in {daysAway} days",
            -1 => "yesterday",
            _ => $"{-daysAway} days ago",
        };
        DateText = $"{activity.Date:ddd d MMM} · {when}";
        IsPast = daysAway < 0;

        var day = report?.GetDay(activity.Day);
        if (day is not null)
        {
            HasForecast = true;
            ForecastIcon = WeatherCodes.Icon(day.WeatherCode);
            ForecastText = $"{units.Temperature(day.MaxC)} / {units.Temperature(day.MinC)} · " +
                           $"{UnitFormatter.Percent(day.PrecipitationProbability)} rain · {units.Wind(day.WindMaxKmh)}";
        }
        else
        {
            ForecastText = IsPast
                ? "This date has passed"
                : daysAway >= WeatherApiService.DaysRequested
                    ? $"Forecast available {daysAway - WeatherApiService.DaysRequested + 1} day(s) before"
                    : "Forecast not loaded yet";
        }

        var verdict = SuitabilityEvaluator.Evaluate(activity.Kind, day, settings, units);
        Level = verdict.Level;
        LevelText = activity.IsCompleted ? "Done" : verdict.Label;
        LevelColor = activity.IsCompleted ? Color.FromArgb("#1E6FD9") : SuitabilityColors.For(verdict.Level);
        Reasons = day is null ? string.Empty : string.Join(" · ", verdict.Reasons);

        // Suggest a better day if this one looks poor or doubtful.
        if (!activity.IsCompleted && report is not null && verdict.Level is SuitabilityLevel.Fair or SuitabilityLevel.Poor)
        {
            var better = SuitabilityEvaluator.FindBetterDay(activity.Kind, report, today, verdict.Score, settings, units);
            if (better is { } b)
                BetterDayText = $"💡 {b.Day.Date:dddd d MMM} looks better ({b.Result.Label.ToLowerInvariant()})";
        }

        Notes = activity.Notes;
    }

    public PlannedActivity Activity { get; }
    public string Title => Activity.Title;
    public string KindEmoji { get; }
    public string KindName { get; }
    public string LocationName { get; }
    public string DateText { get; }
    public bool IsPast { get; }
    public bool IsCompleted => Activity.IsCompleted;
    public string CheckGlyph => IsCompleted ? "✓" : string.Empty;
    public bool HasForecast { get; }
    public string ForecastIcon { get; } = "wx_cloudy.png";
    public string ForecastText { get; }
    public SuitabilityLevel Level { get; }
    public string LevelText { get; }
    public Color LevelColor { get; }
    public string Reasons { get; }
    public bool HasReasons => !string.IsNullOrEmpty(Reasons);
    public string? BetterDayText { get; }
    public bool HasBetterDay => !string.IsNullOrEmpty(BetterDayText);
    public string? Notes { get; }
    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);
    public bool NeedsAttention => !IsCompleted && !IsPast && Level is SuitabilityLevel.Fair or SuitabilityLevel.Poor;
}

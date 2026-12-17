using WeatherStation.Models;

namespace WeatherStation.Services;

public enum SuitabilityLevel { Unknown, Good, Fair, Poor }

/// <summary>The verdict for one activity on one day, with the reasons behind it.</summary>
public class Suitability
{
    public SuitabilityLevel Level { get; init; }
    public IReadOnlyList<string> Reasons { get; init; } = [];

    /// <summary>Lower is better. Used to pick the best day.</summary>
    public double Score { get; init; }

    public string Label => Level switch
    {
        SuitabilityLevel.Good => "Good",
        SuitabilityLevel.Fair => "Check weather",
        SuitabilityLevel.Poor => "Poor",
        _ => "No forecast yet",
    };
}

/// <summary>
/// The "brain" of the activity planner. Each kind of activity has its own tolerances
/// (a picnic hates rain, cycling hates wind, the beach needs warmth), which are combined with
/// the rain and wind thresholds from Settings to rate a day as Good, Fair or Poor.
/// </summary>
public static class SuitabilityEvaluator
{
    /// <summary>How sensitive an activity is. Multipliers scale the thresholds from Settings.</summary>
    private sealed record Profile(bool Outdoor, double RainFactor, double WindFactor, double MinTempC, double MaxTempC, bool SnowIsPoor);

    private static Profile ProfileFor(ActivityKind kind) => kind switch
    {
        ActivityKind.Walk => new(true, 1.0, 1.0, -5, 30, false),
        ActivityKind.Run => new(true, 1.1, 1.0, -5, 26, false),
        ActivityKind.Cycling => new(true, 0.9, 0.75, 0, 30, true),
        ActivityKind.Hike => new(true, 0.9, 0.85, -2, 28, true),
        ActivityKind.Picnic => new(true, 0.6, 0.8, 14, 32, true),
        ActivityKind.Beach => new(true, 0.6, 0.8, 18, 38, true),
        ActivityKind.Sport => new(true, 1.0, 0.9, 2, 30, true),
        ActivityKind.Indoor => new(false, 1.0, 1.0, -50, 60, false),
        _ => new(true, 1.0, 1.0, 0, 30, false),
    };

    public static Suitability Evaluate(ActivityKind kind, DayForecast? day, AppSettings settings, UnitFormatter units)
    {
        if (day is null)
            return new Suitability { Level = SuitabilityLevel.Unknown, Score = 99 };

        var profile = ProfileFor(kind);
        var reasons = new List<string>();
        int worst = 0;      // 0 good, 1 fair, 2 poor
        double score = 0;

        void Flag(int severity, string reason)
        {
            worst = Math.Max(worst, severity);
            reasons.Add(reason);
        }

        // Thunderstorms are bad for everything outdoors; for indoor plans they may affect travel.
        if (WeatherCodes.IsThunder(day.WeatherCode))
            Flag(profile.Outdoor ? 2 : 1, profile.Outdoor ? "Thunderstorms forecast" : "Thunderstorms may affect travel");

        if (WeatherCodes.IsSnowOrIce(day.WeatherCode))
            Flag(profile.Outdoor && profile.SnowIsPoor ? 2 : 1, "Snow or ice forecast");

        if (profile.Outdoor)
        {
            double rainLimit = settings.RainWarningPercent * profile.RainFactor;
            double windLimit = settings.WindWarningKmh * profile.WindFactor;

            if (day.PrecipitationProbability is double rain)
            {
                score += rain / 100.0;
                if (rain >= rainLimit) Flag(2, $"{rain:0}% chance of rain");
                else if (rain >= rainLimit - 20) Flag(1, $"{rain:0}% chance of rain");
            }

            if (day.WindMaxKmh is double wind)
            {
                score += wind / 100.0;
                if (wind >= windLimit) Flag(2, $"Strong wind ({units.Wind(wind)})");
                else if (wind >= windLimit * 0.75) Flag(1, $"Breezy ({units.Wind(wind)})");
            }

            if (day.MaxC is double max)
            {
                if (max < profile.MinTempC - 6) Flag(2, $"Very cold (high of {units.Temperature(max)})");
                else if (max < profile.MinTempC) Flag(1, $"Chilly (high of {units.Temperature(max)})");
                else if (max > profile.MaxTempC + 5) Flag(2, $"Very hot (high of {units.Temperature(max)})");
                else if (max > profile.MaxTempC) Flag(1, $"Hot (high of {units.Temperature(max)})");
            }
        }

        if (reasons.Count == 0)
            reasons.Add(profile.Outdoor ? "Weather looks fine" : "Indoors — weather won't matter");

        return new Suitability
        {
            Level = worst switch { 0 => SuitabilityLevel.Good, 1 => SuitabilityLevel.Fair, _ => SuitabilityLevel.Poor },
            Reasons = reasons,
            Score = worst * 10 + score,
        };
    }

    /// <summary>
    /// Looks through the forecast for the best day (from today on) for this kind of activity.
    /// Returns null if no day is clearly better than <paramref name="currentScore"/>.
    /// </summary>
    public static (DayForecast Day, Suitability Result)? FindBetterDay(ActivityKind kind, WeatherReport report, DateOnly today, double currentScore, AppSettings settings, UnitFormatter units)
    {
        var best = report.Days
            .Where(d => d.Date >= today)
            .Select(d => (Day: d, Result: Evaluate(kind, d, settings, units)))
            .Where(x => x.Result.Level != SuitabilityLevel.Unknown)
            .OrderBy(x => x.Result.Score)
            .ThenBy(x => x.Day.Date)
            .FirstOrDefault();

        if (best.Result is null || best.Result.Score >= currentScore - 5) // must be a whole level better
            return null;
        return best;
    }
}

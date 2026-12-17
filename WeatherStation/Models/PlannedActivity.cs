namespace WeatherStation.Models;

public enum ActivityKind { Walk, Run, Cycling, Hike, Picnic, Beach, Sport, Indoor, Other }

/// <summary>An activity the user has planned for a date and place. Saved to activities.json.</summary>
public class PlannedActivity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public ActivityKind Kind { get; set; } = ActivityKind.Walk;
    public string LocationId { get; set; } = LocationCatalog.DefaultLocationId;

    /// <summary>Only the date part is used.</summary>
    public DateTime Date { get; set; } = DateTime.Today;

    public string? Notes { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? CompletedAt { get; set; }

    public DateOnly Day => DateOnly.FromDateTime(Date);
}

public class ActivitiesFile
{
    public List<PlannedActivity> Activities { get; set; } = new();
}

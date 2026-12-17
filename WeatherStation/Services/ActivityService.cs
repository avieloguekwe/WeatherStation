using WeatherStation.Models;

namespace WeatherStation.Services;

/// <summary>Stores the user's planned activities in activities.json.</summary>
public class ActivityService
{
    private const string FileName = "activities.json";
    public const int MaxTitleLength = 60;

    private readonly JsonFileStore _store;
    private ActivitiesFile _file = new();
    private Task? _loadTask;

    public ActivityService(JsonFileStore store)
    {
        _store = store;
    }

    public event EventHandler? ActivitiesChanged;

    public Task EnsureLoadedAsync() => _loadTask ??= LoadAsync();

    private async Task LoadAsync()
    {
        _file = await _store.LoadAsync<ActivitiesFile>(FileName);
        _file.Activities ??= new();

        // Drop entries a damaged file could contain (no id or no title) and fix bad values.
        _file.Activities.RemoveAll(a => a is null || a.Id == Guid.Empty || string.IsNullOrWhiteSpace(a.Title));
        foreach (var a in _file.Activities)
        {
            if (!Enum.IsDefined(a.Kind)) a.Kind = ActivityKind.Other;
            if (string.IsNullOrWhiteSpace(a.LocationId)) a.LocationId = LocationCatalog.DefaultLocationId;
            if (a.Title.Length > MaxTitleLength) a.Title = a.Title[..MaxTitleLength];
        }
    }

    public IReadOnlyList<PlannedActivity> All => _file.Activities.OrderBy(a => a.Date).ToList();

    public PlannedActivity? Find(Guid id) => _file.Activities.FirstOrDefault(a => a.Id == id);

    public int CountUpcomingAt(string locationId) =>
        _file.Activities.Count(a => !a.IsCompleted && a.LocationId == locationId && a.Date.Date >= DateTime.Today);

    /// <summary>Adds a new activity or replaces the one with the same Id.</summary>
    public async Task SaveAsync(PlannedActivity activity)
    {
        activity.Title = activity.Title.Trim();
        activity.Notes = string.IsNullOrWhiteSpace(activity.Notes) ? null : activity.Notes.Trim();
        activity.Date = activity.Date.Date;

        int index = _file.Activities.FindIndex(a => a.Id == activity.Id);
        if (index >= 0)
            _file.Activities[index] = activity;
        else
            _file.Activities.Add(activity);

        await PersistAsync();
    }

    public async Task SetCompletedAsync(Guid id, bool completed)
    {
        var activity = Find(id);
        if (activity is null)
            return;

        activity.IsCompleted = completed;
        activity.CompletedAt = completed ? DateTime.Now : null;
        await PersistAsync();
    }

    public async Task DeleteAsync(Guid id)
    {
        if (_file.Activities.RemoveAll(a => a.Id == id) > 0)
            await PersistAsync();
    }

    private async Task PersistAsync()
    {
        ActivitiesChanged?.Invoke(this, EventArgs.Empty);
        await _store.SaveAsync(FileName, _file);
    }
}

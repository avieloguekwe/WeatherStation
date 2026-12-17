using System.Collections.ObjectModel;
using System.Windows.Input;
using WeatherStation.Models;
using WeatherStation.Services;

namespace WeatherStation.ViewModels;

/// <summary>
/// The "Planner" tab: the user's planned activities, each shown with the forecast for its
/// date and place and a Good / Check weather / Poor verdict (with a better day suggested).
/// </summary>
public class PlannerViewModel : BaseViewModel
{
    public const string Upcoming = "Upcoming";
    public const string Completed = "Completed";
    public const string All = "All";

    private readonly ActivityService _activities;
    private readonly LocationService _locations;
    private readonly ForecastService _forecasts;
    private readonly SettingsService _settings;
    private readonly UnitFormatter _units;

    private readonly Dictionary<string, WeatherReport?> _reports = new();
    private bool _initialised;
    private string _filter = Upcoming;
    private string _summary = string.Empty;
    private string _emptyText = string.Empty;
    private bool _isRefreshing;

    public PlannerViewModel(ActivityService activities, LocationService locations, ForecastService forecasts,
        SettingsService settings, UnitFormatter units)
    {
        _activities = activities;
        _locations = locations;
        _forecasts = forecasts;
        _settings = settings;
        _units = units;

        AddCommand = new AsyncCommand(() => Shell.Current.GoToAsync(Routes.ActivityEdit));
        EditCommand = new AsyncCommand<ActivityItem>(item =>
            Shell.Current.GoToAsync($"{Routes.ActivityEdit}?id={item.Activity.Id}"));
        ToggleCompleteCommand = new AsyncCommand<ActivityItem>(item =>
            _activities.SetCompletedAsync(item.Activity.Id, !item.IsCompleted));
        DeleteCommand = new AsyncCommand<ActivityItem>(DeleteAsync);
        SetFilterCommand = new Command<string>(f => Filter = f);
        RefreshCommand = new Command(() => _ = LoadForecastsAsync(force: true));
    }

    public ObservableCollection<ActivityItem> Items { get; } = new();

    public string Filter
    {
        get => _filter;
        set
        {
            if (SetProperty(ref _filter, value))
            {
                Rebuild();
                FilterChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public string Summary { get => _summary; private set => SetProperty(ref _summary, value); }

    public string EmptyText
    {
        get => _emptyText;
        private set
        {
            if (SetProperty(ref _emptyText, value))
                OnPropertyChanged(nameof(IsEmpty));
        }
    }

    public bool IsEmpty => Items.Count == 0;

    public bool IsRefreshing { get => _isRefreshing; set => SetProperty(ref _isRefreshing, value); }

    public bool AnimationsEnabled => _settings.Current.AnimationsEnabled;

    public ICommand AddCommand { get; }
    public ICommand EditCommand { get; }
    public ICommand ToggleCompleteCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand SetFilterCommand { get; }
    public ICommand RefreshCommand { get; }

    /// <summary>Lets the page animate the list when the filter changes.</summary>
    public event EventHandler? FilterChanged;

    public async Task OnAppearingAsync()
    {
        if (!_initialised)
        {
            _initialised = true;
            await Task.WhenAll(_activities.EnsureLoadedAsync(), _locations.EnsureLoadedAsync(), _forecasts.EnsureLoadedAsync());
            _activities.ActivitiesChanged += (_, _) => _ = LoadForecastsAsync(force: false);
            _settings.SettingsChanged += (_, _) => Rebuild();
        }

        await LoadForecastsAsync(force: false);
    }

    /// <summary>
    /// Gets the forecast for every place that has an upcoming activity. Each place is fetched once
    /// (not once per activity), all in parallel, and the cache means most calls need no network.
    /// </summary>
    private async Task LoadForecastsAsync(bool force)
    {
        Rebuild(); // show the list straight away with whatever is cached

        var today = DateTime.Today;
        var locationIds = _activities.All
            .Where(a => !a.IsCompleted && a.Date >= today && a.Date < today.AddDays(WeatherApiService.DaysRequested))
            .Select(a => a.LocationId)
            .Distinct()
            .ToList();

        IsBusy = true;
        try
        {
            var tasks = locationIds
                .Select(id => _locations.Find(id))
                .OfType<Location>()
                .Select(loc => _forecasts.GetForecastAsync(loc, force))
                .ToList();

            var results = await Task.WhenAll(tasks);
            foreach (var result in results.Where(r => r.Report is not null))
                _reports[result.Report!.Location.Id] = result.Report;

            var failed = results.FirstOrDefault(r => r.ErrorMessage is not null);
            StatusMessage = failed?.ErrorMessage;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Planner] {ex}");
            StatusMessage = "Could not update the forecasts for your activities.";
        }
        finally
        {
            IsBusy = false;
            IsRefreshing = false;
        }

        Rebuild();
    }

    private void Rebuild()
    {
        var today = DateTime.Today;
        var all = _activities.All;

        IEnumerable<PlannedActivity> filtered = Filter switch
        {
            Completed => all.Where(a => a.IsCompleted).OrderByDescending(a => a.Date),
            All => all.OrderBy(a => a.Date),
            _ => all.Where(a => !a.IsCompleted).OrderBy(a => a.Date),
        };

        var items = filtered.Select(a =>
        {
            var location = _locations.Find(a.LocationId);
            var report = location is null ? null : _reports.GetValueOrDefault(location.Id) ?? _forecasts.GetCachedReport(location);
            return new ActivityItem(a, location, report, _settings.Current, _units);
        }).ToList();

        Items.Clear();
        foreach (var item in items)
            Items.Add(item);

        int upcoming = all.Count(a => !a.IsCompleted && a.Date >= today);
        int attention = items.Count(i => i.NeedsAttention);
        int done = all.Count(a => a.IsCompleted);
        Summary = $"{upcoming} upcoming · {done} completed" + (attention > 0 ? $" · {attention} may need a rethink" : string.Empty);

        EmptyText = Filter switch
        {
            Completed => "Nothing completed yet. Tick an activity when you've done it.",
            _ when all.Count == 0 => "No activities yet. Tap \"+ New activity\" to plan one and see if the weather suits it.",
            _ => "Nothing to show here.",
        };
        OnPropertyChanged(nameof(IsEmpty));
    }

    private async Task DeleteAsync(ActivityItem item)
    {
        bool confirm = await Shell.Current.DisplayAlertAsync("Delete activity",
            $"Delete \"{item.Title}\"? This cannot be undone.", "Delete", "Cancel");
        if (confirm)
            await _activities.DeleteAsync(item.Activity.Id);
    }
}

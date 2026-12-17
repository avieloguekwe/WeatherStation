using System.Collections.ObjectModel;
using System.Windows.Input;
using WeatherStation.Models;
using WeatherStation.Services;

namespace WeatherStation.ViewModels;

/// <summary>
/// Summary of one side of the comparison. A record, so two summaries with the same values are
/// "equal" and SetProperty skips the update (no needless re-render or image reload).
/// </summary>
public record CompareSide
{
    public string Name { get; init; } = string.Empty;
    public string Icon { get; init; } = "wx_cloudy.png";
    public string Temperature { get; init; } = UnitFormatter.Missing;
    public string Condition { get; init; } = string.Empty;
    public string FeelsLike { get; init; } = UnitFormatter.Missing;
    public string Humidity { get; init; } = UnitFormatter.Missing;
    public string Wind { get; init; } = UnitFormatter.Missing;
    public string RainToday { get; init; } = UnitFormatter.Missing;
    public string HighLow { get; init; } = string.Empty;
    public string? Error { get; init; }
    public bool HasError => !string.IsNullOrEmpty(Error);
}

/// <summary>One day in the side-by-side table.</summary>
public class CompareRow
{
    public string DayLabel { get; init; } = string.Empty;
    public string IconA { get; init; } = "wx_cloudy.png";
    public string TempsA { get; init; } = string.Empty;
    public string RainA { get; init; } = string.Empty;
    public string IconB { get; init; } = "wx_cloudy.png";
    public string TempsB { get; init; } = string.Empty;
    public string RainB { get; init; } = string.Empty;
    public bool AIsWarmer { get; init; }
    public bool BIsWarmer { get; init; }
}

/// <summary>
/// The "Compare" tab: two places side by side, a day-by-day table and some plain-English
/// conclusions (which is warmer, drier, windier, and better for outdoor plans).
/// </summary>
public class CompareViewModel : BaseViewModel
{
    private const int DaysCompared = 7;

    private readonly LocationService _locations;
    private readonly ForecastService _forecasts;
    private readonly SettingsService _settings;
    private readonly UnitFormatter _units;

    private bool _initialised;
    private Location? _selectedA;
    private Location? _selectedB;
    private CompareSide? _sideA;
    private CompareSide? _sideB;
    private IReadOnlyList<Location> _allLocations = [];
    private WeatherReport? _reportA;
    private WeatherReport? _reportB;

    public CompareViewModel(LocationService locations, ForecastService forecasts, SettingsService settings, UnitFormatter units)
    {
        _locations = locations;
        _forecasts = forecasts;
        _settings = settings;
        _units = units;

        SwapCommand = new AsyncCommand(SwapAsync);
        RefreshCommand = new AsyncCommand(() => CompareAsync(force: true));
    }

    public IReadOnlyList<Location> AllLocations { get => _allLocations; private set => SetProperty(ref _allLocations, value); }

    public Location? SelectedA
    {
        get => _selectedA;
        set
        {
            if (SetProperty(ref _selectedA, value) && _initialised)
                _ = CompareAsync(force: false);
        }
    }

    public Location? SelectedB
    {
        get => _selectedB;
        set
        {
            if (SetProperty(ref _selectedB, value) && _initialised)
                _ = CompareAsync(force: false);
        }
    }

    public CompareSide? SideA
    {
        get => _sideA;
        private set
        {
            if (SetProperty(ref _sideA, value))
                OnPropertyChanged(nameof(IconA));
        }
    }

    public CompareSide? SideB
    {
        get => _sideB;
        private set
        {
            if (SetProperty(ref _sideB, value))
                OnPropertyChanged(nameof(IconB));
        }
    }

    // Images are bound to these direct properties: on Windows an Image bound through a
    // nested path (SideA.Icon) did not display, while direct string properties do.
    public string IconA => SideA?.Icon ?? "wx_cloudy.png";
    public string IconB => SideB?.Icon ?? "wx_cloudy.png";

    public string NameA => SelectedA?.Name ?? "A";
    public string NameB => SelectedB?.Name ?? "B";

    public ObservableCollection<CompareRow> Rows { get; } = new();
    public ObservableCollection<string> Insights { get; } = new();

    public bool HasResults => Rows.Count > 0;

    public ICommand SwapCommand { get; }
    public ICommand RefreshCommand { get; }

    public async Task OnAppearingAsync()
    {
        await Task.WhenAll(_locations.EnsureLoadedAsync(), _forecasts.EnsureLoadedAsync());
        AllLocations = _locations.AllLocations;

        if (!_initialised)
        {
            // Default: the current place vs. the first favourite (or London / Dublin).
            var a = _locations.Current;
            var b = _locations.Favourites.FirstOrDefault(f => f.Id != a.Id)
                    ?? _locations.Find(a.Id == "london" ? "dublin" : "london");
            _selectedA = a;
            _selectedB = b;
            OnPropertyChanged(nameof(SelectedA));
            OnPropertyChanged(nameof(SelectedB));

            _settings.SettingsChanged += (_, _) => Show();
            _initialised = true;
        }
        else
        {
            // The list may have gained or lost custom places; keep selections valid.
            if (_selectedA is not null && !AllLocations.Contains(_selectedA)) SelectedA = _locations.Current;
            if (_selectedB is not null && !AllLocations.Contains(_selectedB)) SelectedB = _locations.Find("london");
        }

        await CompareAsync(force: false);
    }

    private Task SwapAsync()
    {
        (_selectedA, _selectedB) = (_selectedB, _selectedA);
        OnPropertyChanged(nameof(SelectedA));
        OnPropertyChanged(nameof(SelectedB));
        return CompareAsync(force: false);
    }

    private async Task CompareAsync(bool force)
    {
        var a = SelectedA;
        var b = SelectedB;
        if (a is null || b is null)
            return;

        IsBusy = true;
        StatusMessage = null;
        try
        {
            // Both forecasts load at the same time (the cache usually answers instantly).
            var taskA = _forecasts.GetForecastAsync(a, force);
            var taskB = _forecasts.GetForecastAsync(b, force);
            await Task.WhenAll(taskA, taskB);

            if (a != SelectedA || b != SelectedB)
                return; // selection changed while loading

            _reportA = taskA.Result.Report;
            _reportB = taskB.Result.Report;
            if (_reportA is null || _reportB is null)
            {
                // Show() needs both reports, so show the error on the side cards here instead.
                SideA = BuildSide(a, taskA.Result);
                SideB = BuildSide(b, taskB.Result);
            }
            StatusMessage = taskA.Result.IsStale || taskB.Result.IsStale ? "Some data is older because the latest forecast could not be downloaded." : null;
            Show();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Compare] {ex}");
            StatusMessage = "Could not compare these places right now.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private CompareSide BuildSide(Location location, ForecastResult result)
    {
        var report = result.Report;
        if (report is null)
            return new CompareSide { Name = location.Name, Error = result.ErrorMessage ?? "No data" };

        var current = report.Current;
        var today = report.Today;
        return new CompareSide
        {
            Name = location.Name,
            Icon = WeatherCodes.Icon(current?.WeatherCode ?? today?.WeatherCode, current?.IsDay ?? true),
            Temperature = _units.Temperature(current?.TemperatureC),
            Condition = WeatherCodes.Describe(current?.WeatherCode ?? today?.WeatherCode),
            FeelsLike = _units.Temperature(current?.FeelsLikeC),
            Humidity = UnitFormatter.Percent(current?.Humidity),
            Wind = _units.Wind(current?.WindKmh),
            RainToday = UnitFormatter.Percent(today?.PrecipitationProbability),
            HighLow = $"H {_units.Temperature(today?.MaxC)} · L {_units.Temperature(today?.MinC)}",
        };
    }

    /// <summary>Builds the table and the conclusions. Re-run when units change.</summary>
    private void Show()
    {
        Rows.Clear();
        Insights.Clear();
        OnPropertyChanged(nameof(NameA));
        OnPropertyChanged(nameof(NameB));

        if (_reportA is null || _reportB is null)
        {
            OnPropertyChanged(nameof(HasResults));
            return;
        }

        // Build the side cards here (also re-run on a unit change, so they update too).
        SideA = BuildSide(_reportA.Location, new ForecastResult { Report = _reportA });
        SideB = BuildSide(_reportB.Location, new ForecastResult { Report = _reportB });

        var todayA = DateOnly.FromDateTime(_reportA.LocalTime);
        var daysA = _reportA.Days.Where(d => d.Date >= todayA).Take(DaysCompared).ToList();

        foreach (var dayA in daysA)
        {
            var dayB = _reportB.GetDay(dayA.Date);
            Rows.Add(new CompareRow
            {
                DayLabel = UnitFormatter.DayLabel(dayA.Date, todayA),
                IconA = WeatherCodes.Icon(dayA.WeatherCode),
                TempsA = $"{_units.Temperature(dayA.MaxC)} / {_units.Temperature(dayA.MinC)}",
                RainA = UnitFormatter.Percent(dayA.PrecipitationProbability),
                IconB = WeatherCodes.Icon(dayB?.WeatherCode),
                TempsB = dayB is null ? UnitFormatter.Missing : $"{_units.Temperature(dayB.MaxC)} / {_units.Temperature(dayB.MinC)}",
                RainB = UnitFormatter.Percent(dayB?.PrecipitationProbability),
                AIsWarmer = dayA.MaxC > dayB?.MaxC,
                BIsWarmer = dayB?.MaxC > dayA.MaxC,
            });
        }

        foreach (var insight in BuildInsights(_reportA, _reportB, daysA))
            Insights.Add(insight);

        OnPropertyChanged(nameof(HasResults));
    }

    private IEnumerable<string> BuildInsights(WeatherReport a, WeatherReport b, List<DayForecast> daysA)
    {
        string nameA = a.Location.Name, nameB = b.Location.Name;

        // 1. Temperature right now
        if (a.Current?.TemperatureC is double tA && b.Current?.TemperatureC is double tB)
        {
            double diff = tA - tB;
            yield return Math.Abs(diff) < 0.5
                ? $"🌡 {nameA} and {nameB} are the same temperature right now."
                : $"🌡 {(diff > 0 ? nameA : nameB)} is {_units.TemperatureDifference(diff)} warmer than {(diff > 0 ? nameB : nameA)} right now.";
        }

        // 2. Dry days (rain chance under 30%)
        var daysB = daysA.Select(d => b.GetDay(d.Date)).ToList();
        int dryA = daysA.Count(d => d.PrecipitationProbability < 30);
        int dryB = daysB.Count(d => d?.PrecipitationProbability < 30);
        yield return $"☂ Dry days in the next {daysA.Count}: {nameA} {dryA}, {nameB} {dryB}.";

        // 3. Average high
        var highsA = daysA.Where(d => d.MaxC is not null).Select(d => d.MaxC!.Value).ToList();
        var highsB = daysB.Where(d => d?.MaxC is not null).Select(d => d!.MaxC!.Value).ToList();
        if (highsA.Count > 0 && highsB.Count > 0)
            yield return $"📈 Average high: {nameA} {_units.Temperature(highsA.Average())}, {nameB} {_units.Temperature(highsB.Average())}.";

        // 4. Wind today
        if (a.Today?.WindMaxKmh is double wA && b.Today?.WindMaxKmh is double wB && Math.Abs(wA - wB) >= 5)
            yield return $"💨 Windier today: {(wA > wB ? nameA : nameB)} ({_units.Wind(Math.Max(wA, wB))} vs {_units.Wind(Math.Min(wA, wB))}).";

        // 5. Which is better for a walk this week, using the planner's own rules.
        var settings = _settings.Current;
        int goodA = daysA.Count(d => SuitabilityEvaluator.Evaluate(ActivityKind.Walk, d, settings, _units).Level == SuitabilityLevel.Good);
        int goodB = daysB.Count(d => SuitabilityEvaluator.Evaluate(ActivityKind.Walk, d, settings, _units).Level == SuitabilityLevel.Good);
        yield return goodA == goodB
            ? $"🚶 Both have {goodA} good day(s) for outdoor plans."
            : $"🚶 Better for outdoor plans: {(goodA > goodB ? nameA : nameB)} ({Math.Max(goodA, goodB)} good days vs {Math.Min(goodA, goodB)}).";
    }
}

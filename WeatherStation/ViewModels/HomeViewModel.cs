using System.Collections.ObjectModel;
using System.Windows.Input;
using WeatherStation.Models;
using WeatherStation.Services;
using WeatherStation.Views.Controls;

namespace WeatherStation.ViewModels;

/// <summary>
/// The "Today" tab: current conditions, hourly chart and daily forecast for the selected place.
/// Cached data is shown immediately, then refreshed in the background if it is older than the
/// refresh-interval setting.
/// </summary>
public class HomeViewModel : BaseViewModel
{
    private readonly LocationService _locations;
    private readonly ForecastService _forecasts;
    private readonly SettingsService _settings;
    private readonly UnitFormatter _units;
    private readonly ActivityService _activities;
    private readonly ImageStorageService _images;
    private readonly JsonFileStore _store;

    private WeatherReport? _report;
    private bool _initialised;
    private bool _isRefreshing;
    private bool _hasData;
    private bool _isFavourite;
    private string _locationName = string.Empty;
    private string _locationSubtitle = string.Empty;
    private string _temperature = UnitFormatter.Missing;
    private string _condition = string.Empty;
    private string _conditionIcon = "wx_cloudy.png";
    private string _highLow = string.Empty;
    private string _feelsLike = UnitFormatter.Missing;
    private string _humidity = UnitFormatter.Missing;
    private string _wind = UnitFormatter.Missing;
    private string _rainChance = UnitFormatter.Missing;
    private string _precipitation = UnitFormatter.Missing;
    private string _sunTimes = UnitFormatter.Missing;
    private string _updatedText = string.Empty;
    private string _emptyMessage = "Loading forecast…";
    private string _activitiesText = string.Empty;
    private Brush _heroBrush = new SolidColorBrush(Color.FromArgb("#3B78C2"));
    private ImageSource? _heroImage;
    private IDrawable? _chart;

    public HomeViewModel(LocationService locations, ForecastService forecasts, SettingsService settings,
        UnitFormatter units, ActivityService activities, ImageStorageService images, JsonFileStore store)
    {
        _locations = locations;
        _forecasts = forecasts;
        _settings = settings;
        _units = units;
        _activities = activities;
        _images = images;
        _store = store;

        RefreshCommand = new Command(() => _ = RefreshAsync(force: true));
        ToggleFavouriteCommand = new AsyncCommand(ToggleFavouriteAsync);
        ChangePhotoCommand = new AsyncCommand(ChangePhotoAsync);
        RemovePhotoCommand = new AsyncCommand(RemovePhotoAsync);
        PlanActivityCommand = new AsyncCommand(() => Shell.Current.GoToAsync($"{Routes.ActivityEdit}?locationId={Uri.EscapeDataString(_locations.Current.Id)}"));
        OpenPlannerCommand = new AsyncCommand(() => Shell.Current.GoToAsync(Routes.Planner));
        ChoosePlaceCommand = new AsyncCommand(() => Shell.Current.GoToAsync(Routes.Places));
        OpenCreditCommand = new AsyncCommand(() => Launcher.Default.OpenAsync(new Uri("https://open-meteo.com/")));
        ToggleDayCommand = new Command<DayItem>(day => day.IsExpanded = !day.IsExpanded);
    }

    // ---------- bindable properties ----------

    public ObservableCollection<DayItem> Days { get; } = new();

    public bool IsRefreshing { get => _isRefreshing; set => SetProperty(ref _isRefreshing, value); }
    public bool HasData { get => _hasData; private set { if (SetProperty(ref _hasData, value)) OnPropertyChanged(nameof(ShowEmpty)); } }
    public bool ShowEmpty => !HasData;
    public string EmptyMessage { get => _emptyMessage; private set => SetProperty(ref _emptyMessage, value); }

    public string LocationName { get => _locationName; private set => SetProperty(ref _locationName, value); }
    public string LocationSubtitle { get => _locationSubtitle; private set => SetProperty(ref _locationSubtitle, value); }

    public bool IsFavourite
    {
        get => _isFavourite;
        private set
        {
            if (SetProperty(ref _isFavourite, value))
                OnPropertyChanged(nameof(FavouriteGlyph));
        }
    }

    public string FavouriteGlyph => IsFavourite ? "★" : "☆";

    public string Temperature { get => _temperature; private set => SetProperty(ref _temperature, value); }
    public string Condition { get => _condition; private set => SetProperty(ref _condition, value); }
    public string ConditionIcon { get => _conditionIcon; private set => SetProperty(ref _conditionIcon, value); }
    public string HighLow { get => _highLow; private set => SetProperty(ref _highLow, value); }
    public string FeelsLike { get => _feelsLike; private set => SetProperty(ref _feelsLike, value); }
    public string Humidity { get => _humidity; private set => SetProperty(ref _humidity, value); }
    public string Wind { get => _wind; private set => SetProperty(ref _wind, value); }
    public string RainChance { get => _rainChance; private set => SetProperty(ref _rainChance, value); }
    public string Precipitation { get => _precipitation; private set => SetProperty(ref _precipitation, value); }
    public string SunTimes { get => _sunTimes; private set => SetProperty(ref _sunTimes, value); }
    public string UpdatedText { get => _updatedText; private set => SetProperty(ref _updatedText, value); }
    public Brush HeroBrush { get => _heroBrush; private set => SetProperty(ref _heroBrush, value); }
    public IDrawable? Chart { get => _chart; private set => SetProperty(ref _chart, value); }

    public ImageSource? HeroImage
    {
        get => _heroImage;
        private set
        {
            if (SetProperty(ref _heroImage, value))
                OnPropertyChanged(nameof(HasHeroImage));
        }
    }

    public bool HasHeroImage => HeroImage is not null;

    public string ActivitiesText
    {
        get => _activitiesText;
        private set
        {
            if (SetProperty(ref _activitiesText, value))
                OnPropertyChanged(nameof(HasActivities));
        }
    }

    public bool HasActivities => !string.IsNullOrEmpty(ActivitiesText);

    public string ForecastHeader => $"{_settings.Current.ForecastDays}-day forecast";

    public bool AnimationsEnabled => _settings.Current.AnimationsEnabled;

    // ---------- commands ----------

    public ICommand RefreshCommand { get; }
    public ICommand ToggleFavouriteCommand { get; }
    public ICommand ChangePhotoCommand { get; }
    public ICommand RemovePhotoCommand { get; }
    public ICommand PlanActivityCommand { get; }
    public ICommand OpenPlannerCommand { get; }
    public ICommand ChoosePlaceCommand { get; }
    public ICommand OpenCreditCommand { get; }
    public ICommand ToggleDayCommand { get; }

    /// <summary>Raised after new data is shown, so the page can play an animation.</summary>
    public event EventHandler? DataShown;

    /// <summary>Raised when the star is toggled, so the page can animate it.</summary>
    public event EventHandler? FavouriteToggled;

    // ---------- loading ----------

    /// <summary>Called by the page every time it appears.</summary>
    public async Task OnAppearingAsync()
    {
        if (!_initialised)
        {
            _initialised = true;
            await Task.WhenAll(_locations.EnsureLoadedAsync(), _activities.EnsureLoadedAsync(), _forecasts.EnsureLoadedAsync());

            _locations.CurrentChanged += (_, _) => _ = RefreshAsync(force: false);
            _locations.DataChanged += (_, _) => UpdateLocationExtras();
            _activities.ActivitiesChanged += (_, _) => UpdateLocationExtras();
            _settings.SettingsChanged += (_, _) => ShowReport(_report, animate: false);

            await ShowStorageWarningsAsync();
        }

        await RefreshAsync(force: false);
    }

    private async Task RefreshAsync(bool force)
    {
        var location = _locations.Current;
        bool switchedPlace = _report?.Location.Id != location.Id;

        UpdateHeader(location);

        // Show whatever is cached straight away so the page is never blank while downloading.
        if (switchedPlace)
        {
            var cached = _forecasts.GetCachedReport(location);
            ShowReport(cached, animate: cached is not null);
            if (cached is null)
                EmptyMessage = "Loading forecast…";
        }

        IsBusy = true;
        try
        {
            var result = await _forecasts.GetForecastAsync(location, force);

            if (_locations.Current.Id != location.Id)
                return; // the user picked another place while this was loading

            if (result.HasData)
                ShowReport(result.Report, animate: !result.FromCache || switchedPlace);
            else
                EmptyMessage = result.ErrorMessage ?? "No forecast available.";

            StatusMessage = result.ErrorMessage;
        }
        catch (Exception ex)
        {
            // This method is started "fire and forget", so nothing may escape from it.
            System.Diagnostics.Debug.WriteLine($"[Home] {ex}");
            StatusMessage = "Something went wrong while loading the forecast.";
        }
        finally
        {
            IsBusy = false;
            IsRefreshing = false;
        }
    }

    private void UpdateHeader(Location location)
    {
        LocationName = location.Name;
        LocationSubtitle = location.Subtitle;
        UpdateLocationExtras();
    }

    /// <summary>Favourite star, custom photo and planned-activity count for the current place.</summary>
    private void UpdateLocationExtras()
    {
        var location = _locations.Current;
        IsFavourite = _locations.IsFavourite(location.Id);

        string? imagePath = _locations.GetImagePath(location.Id);
        HeroImage = imagePath is null ? null : ImageSource.FromFile(imagePath);

        int planned = _activities.CountUpcomingAt(location.Id);
        ActivitiesText = planned switch
        {
            0 => "Plan something here and see if the weather suits it.",
            1 => "1 upcoming activity planned here",
            _ => $"{planned} upcoming activities planned here",
        };
    }

    /// <summary>Turns a report into display strings. Also re-run when units or day count change.</summary>
    private void ShowReport(WeatherReport? report, bool animate)
    {
        _report = report;
        OnPropertyChanged(nameof(ForecastHeader));

        if (report is null)
        {
            // Clear the previous place's values so they are never shown under the new name.
            HasData = false;
            Days.Clear();
            Chart = null;
            Temperature = UnitFormatter.Missing;
            Condition = string.Empty;
            HighLow = string.Empty;
            UpdatedText = string.Empty;
            ConditionIcon = "wx_cloudy.png";
            HeroBrush = new SolidColorBrush(Color.FromArgb("#3B78C2"));
            return;
        }

        var current = report.Current;
        var today = report.Today;
        var todayDate = DateOnly.FromDateTime(report.LocalTime);

        Temperature = _units.Temperature(current?.TemperatureC ?? today?.MaxC);
        Condition = WeatherCodes.Describe(current?.WeatherCode ?? today?.WeatherCode);
        ConditionIcon = WeatherCodes.Icon(current?.WeatherCode ?? today?.WeatherCode, current?.IsDay ?? true);
        HighLow = $"H {_units.Temperature(today?.MaxC)}  ·  L {_units.Temperature(today?.MinC)}";
        FeelsLike = _units.Temperature(current?.FeelsLikeC);
        Humidity = UnitFormatter.Percent(current?.Humidity);
        string direction = UnitFormatter.CompassDirection(current?.WindDirection);
        Wind = $"{_units.Wind(current?.WindKmh)} {direction}".Trim();
        RainChance = UnitFormatter.Percent(today?.PrecipitationProbability);
        Precipitation = UnitFormatter.Millimetres(current?.PrecipitationMm);
        SunTimes = today?.Sunrise is null || today.Sunset is null
            ? UnitFormatter.Missing
            : $"{today.Sunrise:HH\\:mm} / {today.Sunset:HH\\:mm}";
        UpdatedText = $"Updated {ForecastService.Describe(report.RetrievedAtUtc)}";

        var (top, bottom) = WeatherCodes.Gradient(current?.WeatherCode ?? today?.WeatherCode, current?.IsDay ?? true);
        HeroBrush = new LinearGradientBrush(
            new GradientStopCollection { new GradientStop(top, 0f), new GradientStop(bottom, 1f) },
            new Point(0, 0), new Point(0, 1));

        Chart = new TemperatureChart(report.NextHours, _units.ToDisplayTemperature);

        Days.Clear();
        foreach (var day in report.Days.Where(d => d.Date >= todayDate).Take(_settings.Current.ForecastDays))
            Days.Add(new DayItem(day, todayDate, _units));

        HasData = true;
        if (animate)
            DataShown?.Invoke(this, EventArgs.Empty);
    }

    private async Task ShowStorageWarningsAsync()
    {
        var warnings = _store.TakeWarnings();
        if (warnings.Count > 0)
            await ErrorReporter.ShowAsync("Saved data problem", string.Join("\n\n", warnings));
    }

    // ---------- actions ----------

    private async Task ToggleFavouriteAsync()
    {
        IsFavourite = await _locations.ToggleFavouriteAsync(_locations.Current.Id);
        FavouriteToggled?.Invoke(this, EventArgs.Empty);
    }

    private async Task ChangePhotoAsync()
    {
        FileResult? picked;
        try
        {
            picked = await _images.PickImageAsync();
        }
        catch (PermissionException)
        {
            await ErrorReporter.ShowAsync("Permission needed", "The app was not allowed to open your photos.");
            return;
        }

        if (picked is null)
            return; // user cancelled

        try
        {
            await _locations.SetImageAsync(_locations.Current.Id, picked);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            await ErrorReporter.ShowAsync("Could not use that image", ex.Message);
        }
    }

    private Task RemovePhotoAsync() => _locations.RemoveImageAsync(_locations.Current.Id);
}

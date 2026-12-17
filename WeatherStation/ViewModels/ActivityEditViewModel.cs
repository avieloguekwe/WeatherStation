using System.Windows.Input;
using WeatherStation.Models;
using WeatherStation.Services;

namespace WeatherStation.ViewModels;

/// <summary>
/// Add / edit an activity. Receives "id" (edit) or "locationId" (new, preselected place) through
/// Shell query parameters. While the user changes the type, place or date, a live preview shows
/// the forecast and verdict for that choice.
/// </summary>
public class ActivityEditViewModel : BaseViewModel, IQueryAttributable
{
    public const int MaxNotesLength = 500;

    private readonly ActivityService _activities;
    private readonly LocationService _locations;
    private readonly ForecastService _forecasts;
    private readonly SettingsService _settings;
    private readonly UnitFormatter _units;

    private PlannedActivity _activity = new();
    private bool _isEditing;
    private string _title = string.Empty;
    private string? _notes;
    private KindOption _selectedKind = KindOption.All[0];
    private Location? _selectedLocation;
    private DateTime? _date = DateTime.Today;
    private bool _isCompleted;
    private string? _validationMessage;
    private int _previewVersion;

    private string _previewIcon = "wx_cloudy.png";
    private string _previewText = string.Empty;
    private string _previewLevel = string.Empty;
    private Color _previewColor = Colors.Gray;
    private string _previewReasons = string.Empty;
    private string? _betterDayText;
    private DateTime? _betterDay;
    private bool _hasPreviewForecast;

    public ActivityEditViewModel(ActivityService activities, LocationService locations, ForecastService forecasts,
        SettingsService settings, UnitFormatter units)
    {
        _activities = activities;
        _locations = locations;
        _forecasts = forecasts;
        _settings = settings;
        _units = units;

        SaveCommand = new AsyncCommand(SaveAsync);
        DeleteCommand = new AsyncCommand(DeleteAsync);
        CancelCommand = new AsyncCommand(() => Shell.Current.GoToAsync(".."));
        UseBetterDayCommand = new Command(() => { if (_betterDay is not null) Date = _betterDay; });
    }

    // ---------- form fields ----------

    public IReadOnlyList<KindOption> Kinds => KindOption.All;
    public IReadOnlyList<Location> Locations => _locations.AllLocations;
    public DateTime MinimumDate => DateTime.Today.AddDays(-30);
    public DateTime MaximumDate => DateTime.Today.AddYears(1);
    public int TitleMaxLength => ActivityService.MaxTitleLength;
    public int NotesMaxLength => MaxNotesLength;

    public string PageTitle => _isEditing ? "Edit activity" : "New activity";
    public bool IsEditing => _isEditing;

    public string Title
    {
        get => _title;
        set
        {
            if (SetProperty(ref _title, value ?? string.Empty))
                ValidationMessage = null;
        }
    }

    public string? Notes { get => _notes; set => SetProperty(ref _notes, value); }

    public KindOption SelectedKind
    {
        get => _selectedKind;
        set
        {
            if (value is not null && SetProperty(ref _selectedKind, value))
                _ = UpdatePreviewAsync();
        }
    }

    public Location? SelectedLocation
    {
        get => _selectedLocation;
        set
        {
            if (SetProperty(ref _selectedLocation, value))
                _ = UpdatePreviewAsync();
        }
    }

    public DateTime? Date
    {
        get => _date;
        set
        {
            if (SetProperty(ref _date, value?.Date))
                _ = UpdatePreviewAsync();
        }
    }

    public bool IsCompleted { get => _isCompleted; set => SetProperty(ref _isCompleted, value); }

    public string? ValidationMessage
    {
        get => _validationMessage;
        private set
        {
            if (SetProperty(ref _validationMessage, value))
                OnPropertyChanged(nameof(HasValidationMessage));
        }
    }

    public bool HasValidationMessage => !string.IsNullOrEmpty(ValidationMessage);

    // ---------- live forecast preview ----------

    public string PreviewIcon { get => _previewIcon; private set => SetProperty(ref _previewIcon, value); }
    public string PreviewText { get => _previewText; private set => SetProperty(ref _previewText, value); }
    public string PreviewLevel { get => _previewLevel; private set => SetProperty(ref _previewLevel, value); }
    public Color PreviewColor { get => _previewColor; private set => SetProperty(ref _previewColor, value); }
    public string PreviewReasons { get => _previewReasons; private set => SetProperty(ref _previewReasons, value); }
    public bool HasPreviewForecast { get => _hasPreviewForecast; private set => SetProperty(ref _hasPreviewForecast, value); }

    public string? BetterDayText
    {
        get => _betterDayText;
        private set
        {
            if (SetProperty(ref _betterDayText, value))
                OnPropertyChanged(nameof(HasBetterDay));
        }
    }

    public bool HasBetterDay => !string.IsNullOrEmpty(BetterDayText);

    public ICommand SaveCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand UseBetterDayCommand { get; }

    /// <summary>Called by Shell with the query string values, e.g. activity?id=... or activity?locationId=dublin.</summary>
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _ = LoadAsync(query);
    }

    private async Task LoadAsync(IDictionary<string, object> query)
    {
        try
        {
            await Task.WhenAll(_activities.EnsureLoadedAsync(), _locations.EnsureLoadedAsync(), _forecasts.EnsureLoadedAsync());
            OnPropertyChanged(nameof(Locations));

            PlannedActivity? existing = null;
            if (query.TryGetValue("id", out var idValue) && Guid.TryParse(idValue?.ToString(), out var id))
                existing = _activities.Find(id);

            _isEditing = existing is not null;
            _activity = existing is null ? new PlannedActivity() : Clone(existing);

            string? locationId = query.TryGetValue("locationId", out var loc) ? Uri.UnescapeDataString(loc?.ToString() ?? string.Empty) : null;
            if (!_isEditing)
                _activity.LocationId = _locations.Find(locationId)?.Id ?? _locations.Current.Id;

            // Fill the form without triggering one preview per field.
            _title = _activity.Title;
            _notes = _activity.Notes;
            _selectedKind = KindOption.For(_activity.Kind);
            _selectedLocation = _locations.Find(_activity.LocationId) ?? _locations.Current;
            _date = _isEditing ? _activity.Date.Date : DateTime.Today.AddDays(1);
            _isCompleted = _activity.IsCompleted;

            foreach (var name in new[] { nameof(Title), nameof(Notes), nameof(SelectedKind), nameof(SelectedLocation),
                                         nameof(Date), nameof(IsCompleted), nameof(PageTitle), nameof(IsEditing) })
                OnPropertyChanged(name);

            await UpdatePreviewAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ActivityEdit] {ex}");
            StatusMessage = "Could not load this activity.";
        }
    }

    /// <summary>Works on a copy so that pressing Cancel leaves the saved activity untouched.</summary>
    private static PlannedActivity Clone(PlannedActivity a) => new()
    {
        Id = a.Id,
        Title = a.Title,
        Kind = a.Kind,
        LocationId = a.LocationId,
        Date = a.Date,
        Notes = a.Notes,
        IsCompleted = a.IsCompleted,
        CreatedAt = a.CreatedAt,
        CompletedAt = a.CompletedAt,
    };

    private async Task UpdatePreviewAsync()
    {
        var location = SelectedLocation;
        var date = Date;
        var kind = SelectedKind.Kind;
        if (location is null || date is null)
            return;

        // If the user changes something again before this finishes, only the newest result is shown.
        int version = ++_previewVersion;
        IsBusy = true;
        try
        {
            var result = await _forecasts.GetForecastAsync(location);
            if (version != _previewVersion)
                return;

            var day = result.Report?.GetDay(DateOnly.FromDateTime(date.Value));
            var verdict = SuitabilityEvaluator.Evaluate(kind, day, _settings.Current, _units);

            HasPreviewForecast = day is not null;
            PreviewIcon = WeatherCodes.Icon(day?.WeatherCode);
            PreviewLevel = verdict.Label;
            PreviewColor = SuitabilityColors.For(verdict.Level);

            if (day is not null)
            {
                PreviewText = $"{WeatherCodes.Describe(day.WeatherCode)} · {_units.Temperature(day.MaxC)} / {_units.Temperature(day.MinC)} · " +
                              $"{UnitFormatter.Percent(day.PrecipitationProbability)} rain · {_units.Wind(day.WindMaxKmh)}";
                PreviewReasons = string.Join(" · ", verdict.Reasons);
            }
            else
            {
                PreviewText = result.Report is null
                    ? result.ErrorMessage ?? "No forecast available."
                    : date.Value.Date < DateTime.Today
                        ? "This date has passed."
                        : $"The forecast only covers the next {WeatherApiService.DaysRequested} days. Check back nearer the time.";
                PreviewReasons = string.Empty;
            }

            // Suggest a better day within the forecast window.
            BetterDayText = null;
            _betterDay = null;
            if (result.Report is not null && verdict.Level is SuitabilityLevel.Fair or SuitabilityLevel.Poor)
            {
                var better = SuitabilityEvaluator.FindBetterDay(kind, result.Report, DateOnly.FromDateTime(DateTime.Today),
                    verdict.Score, _settings.Current, _units);
                if (better is { } b)
                {
                    _betterDay = b.Day.Date.ToDateTime(TimeOnly.MinValue);
                    BetterDayText = $"{b.Day.Date:dddd d MMM} looks {b.Result.Label.ToLowerInvariant()} — use that day";
                }
            }
        }
        catch (Exception ex)
        {
            // Started "fire and forget" from property setters, so nothing may escape.
            System.Diagnostics.Debug.WriteLine($"[ActivityEdit] preview: {ex}");
            PreviewText = "Could not load the forecast preview.";
        }
        finally
        {
            if (version == _previewVersion)
                IsBusy = false;
        }
    }

    // ---------- save / delete ----------

    private async Task SaveAsync()
    {
        string title = Title.Trim();
        if (title.Length == 0)
        {
            ValidationMessage = "Please give the activity a name.";
            return;
        }
        if (title.Length > ActivityService.MaxTitleLength)
        {
            ValidationMessage = $"The name can be at most {ActivityService.MaxTitleLength} characters.";
            return;
        }
        if (SelectedLocation is null)
        {
            ValidationMessage = "Please choose a place.";
            return;
        }
        if (Date is null)
        {
            ValidationMessage = "Please choose a date.";
            return;
        }

        _activity.Title = title;
        _activity.Notes = Notes is { Length: > MaxNotesLength } ? Notes[..MaxNotesLength] : Notes;
        _activity.Kind = SelectedKind.Kind;
        _activity.LocationId = SelectedLocation.Id;
        _activity.Date = Date.Value;
        if (_activity.IsCompleted != IsCompleted)
            _activity.CompletedAt = IsCompleted ? DateTime.Now : null;
        _activity.IsCompleted = IsCompleted;

        await _activities.SaveAsync(_activity);
        await Shell.Current.GoToAsync("..");
    }

    private async Task DeleteAsync()
    {
        if (!_isEditing)
            return;

        bool confirm = await Shell.Current.DisplayAlertAsync("Delete activity",
            $"Delete \"{_activity.Title}\"? This cannot be undone.", "Delete", "Cancel");
        if (!confirm)
            return;

        await _activities.DeleteAsync(_activity.Id);
        await Shell.Current.GoToAsync("..");
    }
}

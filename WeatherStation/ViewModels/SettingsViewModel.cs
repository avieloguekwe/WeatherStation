using System.Windows.Input;
using WeatherStation.Models;
using WeatherStation.Services;

namespace WeatherStation.ViewModels;

/// <summary>An entry in the "Default location" picker. Id null = "Last place I viewed".</summary>
public record LocationOption(string? Id, string Name)
{
    public override string ToString() => Name;
}

/// <summary>
/// The Settings tab. Each property writes straight through to <see cref="SettingsService"/>,
/// which applies the change everywhere and saves settings.json.
/// </summary>
public class SettingsViewModel : BaseViewModel
{
    private readonly SettingsService _settings;
    private readonly LocationService _locations;
    private readonly ForecastService _forecasts;
    private readonly JsonFileStore _store;

    private bool _loading;
    private CancellationTokenSource? _sliderSaveDelay;
    private IReadOnlyList<LocationOption> _locationOptions = Array.Empty<LocationOption>();
    private LocationOption? _selectedDefaultLocation;
    private string _cacheInfo = string.Empty;

    public SettingsViewModel(SettingsService settings, LocationService locations, ForecastService forecasts, JsonFileStore store)
    {
        _settings = settings;
        _locations = locations;
        _forecasts = forecasts;
        _store = store;

        ClearCacheCommand = new AsyncCommand(ClearCacheAsync);
        ResetCommand = new AsyncCommand(ResetAsync);
        OpenCreditCommand = new AsyncCommand(() => Launcher.Default.OpenAsync(new Uri("https://open-meteo.com/")));
    }

    private AppSettings S => _settings.Current;

    // ---------- option lists (index order matches the enums) ----------

    public IReadOnlyList<string> TemperatureUnits { get; } = new[] { "Celsius (°C)", "Fahrenheit (°F)" };
    public IReadOnlyList<string> WindUnits { get; } = new[] { "km/h", "mph", "m/s", "knots" };
    public IReadOnlyList<string> Themes { get; } = new[] { "Match my device", "Light", "Dark" };
    public IReadOnlyList<string> TextSizes { get; } = new[] { "Small", "Normal", "Large" };
    public IReadOnlyList<string> ForecastDayChoices { get; } = AppSettings.ForecastDayOptions.Select(d => $"{d} days").ToArray();
    public IReadOnlyList<string> RefreshChoices { get; } = AppSettings.RefreshOptions
        .Select(m => m < 60 ? $"Every {m} minutes" : m == 60 ? "Every hour" : $"Every {m / 60} hours").ToArray();

    public IReadOnlyList<LocationOption> LocationOptions { get => _locationOptions; private set => SetProperty(ref _locationOptions, value); }

    // ---------- settings ----------

    public int TemperatureUnitIndex
    {
        get => (int)S.TemperatureUnit;
        set => Update(s => s.TemperatureUnit = (TemperatureUnit)Math.Max(0, value));
    }

    public int WindUnitIndex
    {
        get => (int)S.WindUnit;
        set => Update(s => s.WindUnit = (WindSpeedUnit)Math.Max(0, value));
    }

    public int ThemeIndex
    {
        get => (int)S.Theme;
        set => Update(s => s.Theme = (ThemePreference)Math.Max(0, value));
    }

    public int TextSizeIndex
    {
        get => (int)S.TextSize;
        set => Update(s => s.TextSize = (TextSizePreference)Math.Max(0, value));
    }

    public int ForecastDaysIndex
    {
        get => Array.IndexOf(AppSettings.ForecastDayOptions, S.ForecastDays);
        set { if (value >= 0) Update(s => s.ForecastDays = AppSettings.ForecastDayOptions[value]); }
    }

    public int RefreshIndex
    {
        get => Array.IndexOf(AppSettings.RefreshOptions, S.RefreshIntervalMinutes);
        set { if (value >= 0) Update(s => s.RefreshIntervalMinutes = AppSettings.RefreshOptions[value]); }
    }

    public bool AnimationsEnabled
    {
        get => S.AnimationsEnabled;
        set => Update(s => s.AnimationsEnabled = value);
    }

    public LocationOption? SelectedDefaultLocation
    {
        get => _selectedDefaultLocation;
        set
        {
            if (value is null || !SetProperty(ref _selectedDefaultLocation, value))
                return;
            Update(s => s.DefaultLocationId = value.Id);
        }
    }

    /// <summary>Slider values are rounded to steps of 5 and saved shortly after the user stops dragging.</summary>
    public double RainWarningPercent
    {
        get => S.RainWarningPercent;
        set
        {
            int rounded = (int)(Math.Round(value / 5) * 5);
            if (rounded == S.RainWarningPercent) return;
            S.RainWarningPercent = rounded;
            OnPropertyChanged();
            OnPropertyChanged(nameof(RainWarningText));
            SaveSliderSoon();
        }
    }

    public double WindWarningKmh
    {
        get => S.WindWarningKmh;
        set
        {
            int rounded = (int)(Math.Round(value / 5) * 5);
            if (rounded == S.WindWarningKmh) return;
            S.WindWarningKmh = rounded;
            OnPropertyChanged();
            OnPropertyChanged(nameof(WindWarningText));
            SaveSliderSoon();
        }
    }

    public string RainWarningText => $"Flag outdoor plans at {S.RainWarningPercent}% chance of rain or more";

    public string WindWarningText =>
        $"Flag outdoor plans at {Math.Round(UnitFormatter.ConvertWind(S.WindWarningKmh, S.WindUnit))} {WindSymbol} wind or more";

    private string WindSymbol => S.WindUnit switch
    {
        WindSpeedUnit.MilesPerHour => "mph",
        WindSpeedUnit.MetresPerSecond => "m/s",
        WindSpeedUnit.Knots => "kn",
        _ => "km/h",
    };

    // ---------- data / about ----------

    public string CacheInfo { get => _cacheInfo; private set => SetProperty(ref _cacheInfo, value); }
    public string DataFolder => _store.Folder;
    public string AppVersion => $"Version {AppInfo.Current.VersionString}";

    public ICommand ClearCacheCommand { get; }
    public ICommand ResetCommand { get; }
    public ICommand OpenCreditCommand { get; }

    public async Task OnAppearingAsync()
    {
        await Task.WhenAll(_locations.EnsureLoadedAsync(), _forecasts.EnsureLoadedAsync());

        _loading = true;
        try
        {
            var options = new List<LocationOption> { new(null, "Last place I viewed") };
            options.AddRange(_locations.AllLocations.Select(l => new LocationOption(l.Id, l.DisplayName)));
            LocationOptions = options;
            _selectedDefaultLocation = options.FirstOrDefault(o => o.Id == S.DefaultLocationId) ?? options[0];
            RaiseAll();
        }
        finally
        {
            _loading = false;
        }
        UpdateCacheInfo();
    }

    private void Update(Action<AppSettings> change)
    {
        if (_loading)
            return;
        _ = SaveAsync(change);
    }

    private async Task SaveAsync(Action<AppSettings> change)
    {
        try
        {
            await _settings.UpdateAsync(change);
            OnPropertyChanged(nameof(WindWarningText)); // depends on the wind unit
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Settings] {ex}");
            StatusMessage = "Could not save settings.";
        }
    }

    private async void SaveSliderSoon()
    {
        if (_loading)
            return;

        // Wait until the slider has stopped moving for 400 ms, so dragging does not write the file 50 times.
        _sliderSaveDelay?.Cancel();
        var cts = _sliderSaveDelay = new CancellationTokenSource();
        try
        {
            await Task.Delay(400, cts.Token);
            await SaveAsync(_ => { });
        }
        catch (TaskCanceledException)
        {
            // a newer slider movement replaced this one
        }
    }

    private async Task ClearCacheAsync()
    {
        bool ok = await Shell.Current.DisplayAlertAsync("Clear saved forecasts",
            "Delete all saved forecasts? They will be downloaded again when needed.", "Clear", "Cancel");
        if (!ok)
            return;
        await _forecasts.ClearCacheAsync();
        UpdateCacheInfo();
    }

    private async Task ResetAsync()
    {
        bool ok = await Shell.Current.DisplayAlertAsync("Reset settings",
            "Put every setting back to its default? Your places and activities are kept.", "Reset", "Cancel");
        if (!ok)
            return;

        await _settings.ResetAsync();
        _loading = true;
        try
        {
            _selectedDefaultLocation = LocationOptions.FirstOrDefault();
            RaiseAll();
        }
        finally
        {
            _loading = false;
        }
    }

    private void UpdateCacheInfo() =>
        CacheInfo = _forecasts.CachedLocationCount == 1
            ? "1 forecast saved for offline use"
            : $"{_forecasts.CachedLocationCount} forecasts saved for offline use";

    private void RaiseAll()
    {
        foreach (var name in new[]
                 {
                     nameof(TemperatureUnitIndex), nameof(WindUnitIndex), nameof(ThemeIndex), nameof(TextSizeIndex),
                     nameof(ForecastDaysIndex), nameof(RefreshIndex), nameof(AnimationsEnabled), nameof(SelectedDefaultLocation),
                     nameof(RainWarningPercent), nameof(WindWarningKmh), nameof(RainWarningText), nameof(WindWarningText),
                 })
            OnPropertyChanged(name);
    }
}

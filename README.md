# Weather Station

A cross-platform weather app built with **.NET 10 MAUI** (standard XAML app, not Blazor) for
**Windows** and **Android**. It uses the free [Open-Meteo](https://open-meteo.com/) API, needs no
API key, and uses no extra NuGet packages (no Community Toolkit).

Weather data by [Open-Meteo.com](https://open-meteo.com/).

## Features

| Page | What it does |
|------|--------------|
| **Today** | Current conditions (temperature, feels-like, humidity, wind with direction, rain), a 24-hour temperature chart, a 7- or 14-day forecast with highs, lows, rain chance and wind (tap a day for more), an optional custom photo per place, and a favourite star. The layout switches to two columns on wide windows. Pull to refresh. |
| **Places** | Favourites, recently viewed and all places, in groups. Worldwide search through the Open-Meteo geocoding API. Add a found place, remove custom places, clear the recent list. |
| **Compare** | Pick any two places and see them side by side: current weather, a summary of the differences (warmer, wetter, windier) and a day-by-day table. |
| **Planner** | Plan activities (walk, run, cycling, hike, picnic, beach, sport, indoor…) for a date and place. Each activity shows that day's forecast and a **Good / Check weather / Poor** rating with reasons, and can suggest a better day. Filter by upcoming, completed or all. |
| **Settings** | Ten settings, all saved and restored (see below). Also shows the data folder and cache size, and can clear the cache or reset everything. |

### Settings (saved in `settings.json`)

Temperature unit (°C / °F) · wind unit (km/h, mph, m/s, knots) · theme (system / light / dark) ·
text size (small / normal / large) · default place · forecast length (7 / 14 days) · refresh
interval (15 min – 3 h) · animations on/off · rain warning level (%) · wind warning level.

Changing a setting takes effect straight away on every page (for example, the theme and text size
change while the app is open) and is saved to disk at once.

## Saved data

Everything is stored as JSON in `FileSystem.AppDataDirectory`:

| File | Contents |
|------|----------|
| `settings.json` | The settings above |
| `userdata.json` | Favourites, recently viewed places, last place viewed, custom places, photo paths |
| `activities.json` | Planned activities |
| `forecast_cache.json` | The last forecast for each place, with the time it was downloaded |
| `images/` | Copies of the photos the user chose with the FilePicker |

* **First run:** a missing file just means "use the defaults" (Dublin is the default place).
* **Damaged file:** the bad file is copied to `*.corrupt`, defaults are used, and the user sees a
  one-off message on the Today page.
* **Safe saving:** files are written to `*.tmp` first and then moved over the real file, so a crash
  during a save cannot leave half a file.

## Error handling

* **Offline / API down / timeout (15 s) / HTTP 429 or 5xx / bad JSON:** each becomes a short,
  friendly message. If a cached forecast exists it is shown instead, marked as saved data with its age.
* **Missing fields in the API reply:** every list from the API is nullable, and values are read with a
  safe index helper, so a missing value shows as "–" instead of crashing.
* **Bad image:** only image types are offered; empty files, files over 15 MB and unsupported types are
  rejected with a message. If a saved photo is later deleted, the app falls back to the coloured background.
* **Bad input:** an activity needs a name (at most 60 characters), a place and a date (the date picker
  allows 30 days back to one year ahead). Place searches need at least 2 characters. Settings loaded
  from disk are checked by `AppSettings.Normalise()`, so a hand-edited value that is out of range is
  reset to a valid one.
* **Unexpected errors:** every button runs through `AsyncCommand`, which catches exceptions and shows an
  alert instead of crashing.

## Architecture

MVVM written by hand (no toolkit), with dependency injection set up in `MauiProgram.cs`.

```
Views (XAML pages)  ──binds to──►  ViewModels  ──use──►  Services  ──►  Open-Meteo API
                                                              │
                                                              └──►  JsonFileStore  ──►  AppData/*.json
```

* `Models/`: plain data classes (locations, forecasts, settings, activities, API reply shapes).
* `Services/`
  * `WeatherApiService`: HTTP calls only; turns every failure into a `WeatherServiceException`.
  * `ForecastService`: decides between the cache and the network; prevents duplicate downloads.
  * `ForecastMapper`: turns Open-Meteo's parallel arrays into `WeatherReport` objects.
  * `JsonFileStore`: all file reading and writing, with corrupt-file handling.
  * `SettingsService`, `LocationService`, `ActivityService`, `ImageStorageService`.
  * `UnitFormatter`, `WeatherCodes`, `SuitabilityEvaluator`: display and planner logic.
* `ViewModels/`: `ObservableObject` (INotifyPropertyChanged), `AsyncCommand`, one view model per page.
* `Views/`: XAML pages with compiled bindings (`x:DataType`), plus `Controls/TemperatureChart`
  (a `GraphicsView` drawable).

Navigation uses a Shell `TabBar` with five tabs, plus a pushed route (`activity?id=…`) for adding and
editing activities.

## Building and running

Requirements: .NET 10 SDK (or newer) with the `maui` workload, and Visual Studio 2026 or the CLI.

```powershell
dotnet build WeatherStation/WeatherStation.csproj -f net10.0-windows10.0.19041.0
dotnet build WeatherStation/WeatherStation.csproj -f net10.0-android
```

In Visual Studio, open `WeatherStation.sln` and choose **Windows Machine** or an Android emulator or device as the target.

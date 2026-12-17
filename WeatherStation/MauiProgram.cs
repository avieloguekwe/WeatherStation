using Microsoft.Extensions.Logging;
using WeatherStation.Services;
using WeatherStation.ViewModels;
using WeatherStation.Views;

namespace WeatherStation;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        RegisterServices(builder.Services);
        RegisterPages(builder.Services);

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }

    private static void RegisterServices(IServiceCollection services)
    {
        // One shared HttpClient for the whole app (creating one per request can exhaust sockets).
        services.AddSingleton(_ =>
        {
            var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("WeatherStation/1.0");
            return http;
        });

        // Singletons: one instance shared by every page, so they all see the same data.
        services.AddSingleton(_ => new JsonFileStore(FileSystem.AppDataDirectory));
        services.AddSingleton<SettingsService>();
        services.AddSingleton<UnitFormatter>();
        services.AddSingleton<ImageStorageService>();
        services.AddSingleton<WeatherApiService>();
        services.AddSingleton<ForecastService>();
        services.AddSingleton<LocationService>();
        services.AddSingleton<ActivityService>();
    }

    private static void RegisterPages(IServiceCollection services)
    {
        // Tab pages live for the whole session, so they are singletons (keeps scroll position and state).
        services.AddSingleton<HomeViewModel>();
        services.AddSingleton<HomePage>();
        services.AddSingleton<PlacesViewModel>();
        services.AddSingleton<PlacesPage>();
        services.AddSingleton<CompareViewModel>();
        services.AddSingleton<ComparePage>();
        services.AddSingleton<PlannerViewModel>();
        services.AddSingleton<PlannerPage>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<SettingsPage>();

        // The add/edit page is created fresh each time it is opened.
        services.AddTransient<ActivityEditViewModel>();
        services.AddTransient<ActivityEditPage>();
    }
}

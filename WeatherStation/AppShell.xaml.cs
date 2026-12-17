using WeatherStation.Views;

namespace WeatherStation;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        // Pages that are pushed on top of a tab (not tabs themselves) need a registered route.
        Routing.RegisterRoute(Routes.ActivityEdit, typeof(ActivityEditPage));
    }
}

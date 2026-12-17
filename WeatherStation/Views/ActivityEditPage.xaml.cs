using WeatherStation.ViewModels;

namespace WeatherStation.Views;

/// <summary>
/// Add / edit page. Shell passes the query parameters (?id= or ?locationId=) to the view model
/// because the view model is the page's BindingContext and implements IQueryAttributable.
/// </summary>
public partial class ActivityEditPage : ContentPage
{
    public ActivityEditPage(ActivityEditViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}

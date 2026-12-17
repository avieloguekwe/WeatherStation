using WeatherStation.Models;

namespace WeatherStation.Views.Controls;

/// <summary>
/// Draws the next 24 hours as a line of temperatures with faint bars for the chance of rain.
/// It is an IDrawable, so it is shown with a GraphicsView (part of standard MAUI, no extra package).
/// </summary>
public class TemperatureChart : IDrawable
{
    private readonly IReadOnlyList<HourPoint> _hours;
    private readonly Func<double?, double?> _toDisplay;

    /// <param name="hours">Hourly points (°C).</param>
    /// <param name="toDisplayUnit">Converts °C to the unit chosen in Settings.</param>
    public TemperatureChart(IReadOnlyList<HourPoint> hours, Func<double?, double?> toDisplayUnit)
    {
        _hours = hours;
        _toDisplay = toDisplayUnit;
    }

    public void Draw(ICanvas canvas, RectF rect)
    {
        var points = _hours
            .Select(h => (h.Time, Temp: _toDisplay(h.TemperatureC), Rain: h.PrecipitationProbability))
            .Where(p => p.Temp is not null)
            .ToList();

        bool dark = Application.Current?.RequestedTheme == AppTheme.Dark;
        var textColor = dark ? Color.FromArgb("#C9D3E3") : Color.FromArgb("#4A5870");
        var lineColor = dark ? Color.FromArgb("#5BA2FF") : Color.FromArgb("#1E6FD9");
        var rainColor = Color.FromArgb("#421E88E5");

        if (points.Count < 2)
        {
            canvas.FontColor = textColor;
            canvas.FontSize = 13;
            canvas.DrawString("Hourly data not available", rect, HorizontalAlignment.Center, VerticalAlignment.Center);
            return;
        }

        const float top = 22, bottom = 22, side = 14;
        float width = rect.Width - side * 2;
        float height = rect.Height - top - bottom;
        double min = points.Min(p => p.Temp!.Value);
        double max = points.Max(p => p.Temp!.Value);
        double range = Math.Max(max - min, 1); // avoid dividing by zero on a flat day

        float X(int i) => side + width * i / (points.Count - 1);
        float Y(double t) => top + height - (float)((t - min) / range) * height;

        // Rain-chance bars along the bottom.
        canvas.FillColor = rainColor;
        float barWidth = Math.Max(2, width / points.Count - 2);
        for (int i = 0; i < points.Count; i++)
        {
            if (points[i].Rain is double rain && rain > 0)
            {
                float barHeight = (float)(rain / 100.0) * height;
                canvas.FillRectangle(X(i) - barWidth / 2, top + height - barHeight, barWidth, barHeight);
            }
        }

        // Temperature line.
        var path = new PathF();
        path.MoveTo(X(0), Y(points[0].Temp!.Value));
        for (int i = 1; i < points.Count; i++)
            path.LineTo(X(i), Y(points[i].Temp!.Value));

        canvas.StrokeColor = lineColor;
        canvas.StrokeSize = 3;
        canvas.StrokeLineJoin = LineJoin.Round;
        canvas.DrawPath(path);

        // Labels every 3 hours: temperature above the point, time below the chart.
        canvas.FontColor = textColor;
        canvas.FontSize = 11;
        canvas.FillColor = lineColor;
        for (int i = 0; i < points.Count; i += 3)
        {
            float x = X(i), y = Y(points[i].Temp!.Value);
            canvas.FillCircle(x, y, 3.5f);
            canvas.DrawString($"{Math.Round(points[i].Temp!.Value):0}°", x - 20, y - 20, 40, 16, HorizontalAlignment.Center, VerticalAlignment.Center);
            canvas.DrawString(points[i].Time.ToString("HH:mm"), x - 22, rect.Height - bottom + 4, 44, 16, HorizontalAlignment.Center, VerticalAlignment.Center);
        }
    }
}

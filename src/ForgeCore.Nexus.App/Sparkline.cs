using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace ForgeCore.Nexus.App;

public enum SparklineTimeAxisMode
{
    Hidden,
    ActualClock,
    RelativeSeconds,
    Elapsed
}

public sealed class Sparkline : Control
{
    public static readonly StyledProperty<IReadOnlyList<double>?> ValuesProperty =
        AvaloniaProperty.Register<Sparkline, IReadOnlyList<double>?>(nameof(Values));

    public static readonly StyledProperty<IReadOnlyList<IReadOnlyList<double>>?> SeriesProperty =
        AvaloniaProperty.Register<Sparkline, IReadOnlyList<IReadOnlyList<double>>?>(nameof(Series));

    public static readonly StyledProperty<IReadOnlyList<string>?> StrokeColorsProperty =
        AvaloniaProperty.Register<Sparkline, IReadOnlyList<string>?>(nameof(StrokeColors));

    public static readonly StyledProperty<IReadOnlyList<DateTimeOffset>?> TimestampsProperty =
        AvaloniaProperty.Register<Sparkline, IReadOnlyList<DateTimeOffset>?>(nameof(Timestamps));

    public static readonly StyledProperty<string> StrokeProperty =
        AvaloniaProperty.Register<Sparkline, string>(nameof(Stroke), "#62D6A5");

    public static readonly StyledProperty<SparklineTimeAxisMode> TimeAxisModeProperty =
        AvaloniaProperty.Register<Sparkline, SparklineTimeAxisMode>(nameof(TimeAxisMode), SparklineTimeAxisMode.ActualClock);

    static Sparkline()
    {
        AffectsRender<Sparkline>(
            ValuesProperty,
            SeriesProperty,
            StrokeColorsProperty,
            TimestampsProperty,
            StrokeProperty,
            TimeAxisModeProperty);
    }

    public IReadOnlyList<double>? Values
    {
        get => GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public IReadOnlyList<IReadOnlyList<double>>? Series
    {
        get => GetValue(SeriesProperty);
        set => SetValue(SeriesProperty, value);
    }

    public IReadOnlyList<string>? StrokeColors
    {
        get => GetValue(StrokeColorsProperty);
        set => SetValue(StrokeColorsProperty, value);
    }

    public IReadOnlyList<DateTimeOffset>? Timestamps
    {
        get => GetValue(TimestampsProperty);
        set => SetValue(TimestampsProperty, value);
    }

    public string Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public SparklineTimeAxisMode TimeAxisMode
    {
        get => GetValue(TimeAxisModeProperty);
        set => SetValue(TimeAxisModeProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        var series = BuildSeries();
        if (series.Count == 0)
        {
            return;
        }

        var plotHeight = TimeAxisMode == SparklineTimeAxisMode.Hidden ? Bounds.Height : Math.Max(Bounds.Height - 18, 12);
        var axisTop = plotHeight + 4;
        var minimum = series.SelectMany(values => values).Min();
        var maximum = series.SelectMany(values => values).Max();
        var range = Math.Max(maximum - minimum, 0.001);

        for (var seriesIndex = 0; seriesIndex < series.Count; seriesIndex++)
        {
            var values = series[seriesIndex];
            var pen = new Pen(Brush.Parse(ColorFor(seriesIndex)), series.Count == 1 ? 2 : 1.8);
            var prior = PointFor(values, 0);
            for (var index = 1; index < values.Count; index++)
            {
                var current = PointFor(values, index);
                context.DrawLine(pen, prior, current);
                prior = current;
            }
        }

        DrawTimeAxis(context, series.Max(values => values.Count), plotHeight, axisTop);

        Point PointFor(IReadOnlyList<double> values, int index)
        {
            var x = index * Bounds.Width / (values.Count - 1);
            var y = plotHeight - ((values[index] - minimum) / range * plotHeight);
            return new Point(x, y);
        }
    }

    private void DrawTimeAxis(DrawingContext context, int pointCount, double plotHeight, double axisTop)
    {
        if (TimeAxisMode == SparklineTimeAxisMode.Hidden || pointCount <= 1)
        {
            return;
        }

        var axisPen = new Pen(Brush.Parse("#344051"), 1);
        var tickPen = new Pen(Brush.Parse("#465365"), 1);
        var textBrush = Brush.Parse("#BFD7FF");
        var typeface = new Typeface("Segoe UI");
        context.DrawLine(axisPen, new Point(0, plotHeight), new Point(Bounds.Width, plotHeight));

        foreach (var position in TickPositions(pointCount))
        {
            var x = position * Bounds.Width / (pointCount - 1);
            context.DrawLine(tickPen, new Point(x, plotHeight), new Point(x, plotHeight + 5));

            var label = LabelFor(position, pointCount);
            var text = new FormattedText(
                label,
                System.Globalization.CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                typeface,
                10,
                textBrush);
            var textX = position == 0
                ? 0
                : position == pointCount - 1
                    ? Bounds.Width - text.Width
                    : x - text.Width / 2;
            context.DrawText(text, new Point(Math.Clamp(textX, 0, Math.Max(Bounds.Width - text.Width, 0)), axisTop));
        }
    }

    private string LabelFor(int position, int pointCount)
    {
        var timestamps = Timestamps;
        if (timestamps is { Count: > 0 } && position < timestamps.Count)
        {
            return TimeAxisMode switch
            {
                SparklineTimeAxisMode.ActualClock => timestamps[position].ToLocalTime().ToString("h:mm.ss", System.Globalization.CultureInfo.CurrentCulture),
                SparklineTimeAxisMode.Elapsed => $"+{Math.Round((timestamps[position] - timestamps[0]).TotalSeconds):0}s",
                SparklineTimeAxisMode.RelativeSeconds => $"{Math.Round((timestamps[position] - timestamps[^1]).TotalSeconds):0}s",
                _ => string.Empty
            };
        }

        var relativeSeconds = pointCount - position - 1;
        return TimeAxisMode switch
        {
            SparklineTimeAxisMode.ActualClock => DateTimeOffset.Now.AddSeconds(-relativeSeconds).ToString("h:mm.ss", System.Globalization.CultureInfo.CurrentCulture),
            SparklineTimeAxisMode.Elapsed => $"+{position:0}s",
            SparklineTimeAxisMode.RelativeSeconds => position == pointCount - 1 ? "now" : $"-{relativeSeconds:0}s",
            _ => string.Empty
        };
    }

    private static IEnumerable<int> TickPositions(int pointCount)
    {
        yield return 0;
        if (pointCount > 4)
        {
            yield return (pointCount - 1) / 2;
        }

        yield return pointCount - 1;
    }

    private List<IReadOnlyList<double>> BuildSeries()
    {
        if (Series is { Count: > 0 } explicitSeries)
        {
            return explicitSeries.Where(values => values.Count > 1).ToList();
        }

        return Values is { Count: > 1 } values ? [values] : [];
    }

    private string ColorFor(int index)
    {
        if (StrokeColors is { Count: > 0 } colors)
        {
            return colors[index % colors.Count];
        }

        return index == 0 ? Stroke : "#9BA7B6";
    }
}

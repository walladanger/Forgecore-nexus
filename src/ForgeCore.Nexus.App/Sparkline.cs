using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace ForgeCore.Nexus.App;

public sealed class Sparkline : Control
{
    public static readonly StyledProperty<IReadOnlyList<double>?> ValuesProperty =
        AvaloniaProperty.Register<Sparkline, IReadOnlyList<double>?>(nameof(Values));

    static Sparkline()
    {
        AffectsRender<Sparkline>(ValuesProperty);
    }

    public IReadOnlyList<double>? Values
    {
        get => GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (Values is not { Count: > 1 } values || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        var minimum = values.Min();
        var maximum = values.Max();
        var range = Math.Max(maximum - minimum, 0.001);
        var pen = new Pen(Brush.Parse("#62D6A5"), 2);
        var prior = PointFor(0);
        for (var index = 1; index < values.Count; index++)
        {
            var current = PointFor(index);
            context.DrawLine(pen, prior, current);
            prior = current;
        }

        Point PointFor(int index)
        {
            var x = index * Bounds.Width / (values.Count - 1);
            var y = Bounds.Height - ((values[index] - minimum) / range * Bounds.Height);
            return new Point(x, y);
        }
    }
}

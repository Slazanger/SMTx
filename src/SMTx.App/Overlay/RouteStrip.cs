using System.Collections.Immutable;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using SkiaSharp;
using SMTx.Core.Routes;
using SMTx.Map;

namespace SMTx.App.Overlay;

/// <summary>One system on the route.</summary>
/// <param name="Hint">The full details of the system.</param>
/// <param name="IsStop">Whether the system is one of the player's waypoints.</param>
/// <param name="IsGate">Whether the connection to this system is a stargate, rather than a jump bridge or wormhole.</param>
public readonly record struct StripDot(string Hint, DangerLevel Level, bool IsStop, bool IsGate);

/// <summary>
/// The route as a row of dots from left to right. Danger levels differ in shape and size as well as in colour: a dot, a ring, and a diamond for the worst.
/// Waypoints have
/// a line below them. Systems that do not fit are counted at the end.
/// </summary>
public sealed class RouteStrip : Control
{
    public static readonly StyledProperty<ImmutableArray<StripDot>> DotsProperty = AvaloniaProperty.Register<RouteStrip, ImmutableArray<StripDot>>(nameof(Dots), []);

    public static readonly StyledProperty<MapTheme> MapThemeProperty = AvaloniaProperty.Register<RouteStrip, MapTheme>(nameof(MapTheme), MapTheme.Dark);

    public static readonly StyledProperty<double> FontSizeProperty = TextBlock.FontSizeProperty.AddOwner<RouteStrip>();

    private const double Tall = 20, Widest = 18, Closest = 8, Danger = 5.5, DefaultRadius = 3;

    static RouteStrip() => AffectsRender<RouteStrip>(DotsProperty, MapThemeProperty, FontSizeProperty);

    public ImmutableArray<StripDot> Dots
    {
        get => GetValue(DotsProperty);
        set => SetValue(DotsProperty, value);
    }

    public MapTheme MapTheme
    {
        get => GetValue(MapThemeProperty);
        set => SetValue(MapThemeProperty, value);
    }

    public double FontSize
    {
        get => GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    /// <summary>How many dots fit, and how far apart they are.</summary>
    /// <param name="room">The space reserved for the number of dots that do not fit.</param>
    public static (int Shown, double Step) Arrange(int dots, double width, double room)
    {
        if (dots == 0 || width < Closest)
        {
            return (0, 0);
        }

        double step = Math.Min(width / dots, Widest);
        return step >= Closest ? (dots, step) : ((int)Math.Max((width - room) / Closest, 0), Closest);
    }

    public override void Render(DrawingContext context)
    {
        // Fill the whole area so that all of it reacts to the pointer, for the tooltips.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        var more = More(Dots.Length);
        var (shown, step) = Arrange(Dots.Length, Bounds.Width, more.Width + 4);
        double middle = Bounds.Height / 2;
        IBrush usual = Brush(MapTheme.Route), some = Brush(MapTheme.DangerZone), high = Brush(MapTheme.Hostile);
        var (line, dashed) = (new ImmutablePen(usual.ToImmutable(), 1.5), new ImmutablePen(usual.ToImmutable(), 1.5, new ImmutableDashStyle([1, 1], 0)));
        for (int i = 1; i < shown; i++)
        {
            context.DrawLine(Dots[i].IsGate ? line : dashed, new Point((i - 0.5) * step, middle), new Point((i + 0.5) * step, middle));
        }

        for (int i = 0; i < shown; i++)
        {
            var place = new Point((i + 0.5) * step, middle);
            switch (Dots[i].Level)
            {
                case DangerLevel.High:
                    context.DrawGeometry(high, null, Diamond(place));
                    break;
                case DangerLevel.Some:
                    context.DrawEllipse(Brush(MapTheme.Background), new ImmutablePen(some.ToImmutable(), 2), place, DefaultRadius + 0.5, DefaultRadius + 0.5);
                    break;
                default:
                    context.DrawEllipse(usual, null, place, DefaultRadius, DefaultRadius);
                    break;
            }

            if (Dots[i].IsStop)
            {
                context.FillRectangle(usual, new Rect(place.X - (step / 2) + 1, Bounds.Height - 2.5, Math.Max(step - 2, 3), 2.5));
            }
        }

        if (shown < Dots.Length)
        {
            var text = More(Dots.Length - shown);
            context.DrawText(text, new Point((shown * step) + 4, middle - (text.Height / 2)));
        }
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new(Math.Min(Dots.Length * Widest, double.IsInfinity(availableSize.Width) ? double.MaxValue : availableSize.Width), Math.Max(Tall, FontSize * 1.4));

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DotsProperty || change.Property == FontSizeProperty)
        {
            InvalidateMeasure();
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var (shown, step) = Arrange(Dots.Length, Bounds.Width, More(Dots.Length).Width + 4);
        int dot = step > 0 ? (int)(e.GetPosition(this).X / step) : -1;
        ToolTip.SetTip(this, dot >= 0 && dot < shown ? Dots[dot].Hint : null);
    }

    private static ImmutableSolidColorBrush Brush(SKColor colour) => new(Color.FromArgb(colour.Alpha, colour.Red, colour.Green, colour.Blue));

    private static StreamGeometry Diamond(Point place)
    {
        var shape = new StreamGeometry();
        using var draw = shape.Open();
        draw.BeginFigure(new Point(place.X, place.Y - Danger), isFilled: true);
        draw.LineTo(new Point(place.X + Danger, place.Y));
        draw.LineTo(new Point(place.X, place.Y + Danger));
        draw.LineTo(new Point(place.X - Danger, place.Y));
        draw.EndFigure(isClosed: true);
        return shape;
    }

    private FormattedText More(int count) =>
        new(string.Create(CultureInfo.InvariantCulture, $"+{count}"), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, FontSize * 0.85, Brush(MapTheme.SystemName));
}

using Avalonia;
using Avalonia.Controls;

namespace SMTx.App.Events;

/// <summary>The parts that a row can show in columns.</summary>
public enum RowPart
{
    Time,
    Icon,
    System,

    /// <summary>The kind of event in words.</summary>
    State,

    /// <summary>The ship or the message. Takes up the remaining room.</summary>
    Detail,

    /// <summary>The ticker of the alliance that took the loss, in lists of kills.</summary>
    Ticker,

    /// <summary>The value of the loss, in ISK. If it is empty, the detail gets its room.</summary>
    Value,
    Sender,
    Distance,
    Actions,
}

/// <summary>
/// Which columns there is room for, and how wide they are. The least important are dropped first, and the system never is. Calculated once for the whole list, so that
/// the columns of all rows line up and nothing has to be measured.
/// </summary>
/// <param name="Unit">The text size. 1 is normal.</param>
/// <param name="Button">The width of each of the two buttons at the end.</param>
/// <param name="Grouped">Events are listed under their system's name, and do not need to repeat it.</param>
public readonly record struct EventColumns(double Unit, bool HasDistance, bool HasDetail, bool HasTime, bool HasState, bool HasValueColumn, bool HasSenderColumn, bool Grouped, bool HasLongTime, double Button = EventColumns.DefaultButtonWidth, bool HasTicker = false)
{
    public const double Gap = 8, DefaultButtonWidth = 26;

    /// <param name="width">The width of a row, without its padding.</param>
    /// <param name="longTime">Whether the time includes "AM" or "PM".</param>
    /// <param name="state">Whether the kind of event is written out. If not, other columns get its room.</param>
    /// <param name="ticker">Whether the list has a column for tickers. The ISK and the victim then need more room.</param>
    public static EventColumns For(double width, double unit, bool grouped, bool longTime, bool state = true, double button = DefaultButtonWidth, bool ticker = false)
    {
        // The width left after the icon, the buttons and the system's name, in units.
        double rest = (width - IconWidth - 2 * button - 2 * Gap) / unit - NameWidth;
        double time = (longTime ? LongTime : ShortTime) + Gap;
        const double Distance = DistanceWidth + Gap, Detail = 70 + Gap;
        double saved = state ? 0 : StateWidth + Gap;
        double worth = 420 - saved + (ticker ? 40 : 0), who = 680 - saved + (ticker ? TickerWidth + Gap : 0);
        return new(
            unit, rest >= Distance - 24, rest >= Distance + Detail, rest >= Distance + Detail + time, state && rest >= 330, rest >= worth, rest >= who, grouped, longTime, button,
            ticker && rest >= Distance + Detail + time + TickerWidth + Gap);
    }

    private const double IconWidth = 16, NameWidth = 100, StateWidth = 112, DistanceWidth = 46, TickerWidth = 52, ShortTime = 34, LongTime = 56;

    /// <param name="hasPlace">If there is no system, the message takes its place, unless it has its own room.</param>
    public bool Shows(RowPart part, bool isHeader, bool hasPlace = true) => part switch
    {
        RowPart.Time => HasTime,
        RowPart.System => isHeader || (!Grouped && (hasPlace || HasDetail)),
        RowPart.Detail => HasDetail || (!isHeader && (Grouped || !hasPlace)),
        RowPart.State => HasState,
        RowPart.Ticker => HasTicker,
        RowPart.Value => HasValueColumn,
        RowPart.Sender => HasSenderColumn,
        RowPart.Distance => HasDistance,
        _ => true,
    };

    public double WidthOf(RowPart part) => part switch
    {
        RowPart.Time => (HasLongTime ? LongTime : ShortTime) * Unit,
        RowPart.Icon => IconWidth,
        RowPart.System => (HasSenderColumn ? NameWidth + 40 : NameWidth) * Unit,
        RowPart.State => StateWidth * Unit,
        RowPart.Ticker => TickerWidth * Unit,
        RowPart.Value => 80 * Unit,
        RowPart.Sender => 190 * Unit,
        RowPart.Distance => DistanceWidth * Unit,
        RowPart.Actions => 2 * Button,
        _ => 0,
    };
}

/// <summary>Arranges the parts of a row in its list's columns. Parts that do not fit are hidden, and are in the row's tooltip.</summary>
public sealed class EventRowPanel : Panel
{
    /// <summary>Set on the list, for all its rows.</summary>
    public static readonly AttachedProperty<EventColumns> ColumnsProperty =
        AvaloniaProperty.RegisterAttached<EventRowPanel, Control, EventColumns>("Columns", EventColumns.For(400, 1, false, false), inherits: true);

    public static readonly AttachedProperty<RowPart> PartProperty = AvaloniaProperty.RegisterAttached<EventRowPanel, Control, RowPart>("Part");

    /// <summary>Whether the row is a group's heading, which starts with its icon.</summary>
    public static readonly StyledProperty<bool> IsHeaderProperty = AvaloniaProperty.Register<EventRowPanel, bool>(nameof(IsHeader));

    /// <summary>Whether the event is in a known system.</summary>
    public static readonly StyledProperty<bool> HasPlaceProperty = AvaloniaProperty.Register<EventRowPanel, bool>(nameof(HasPlace), true);

    static EventRowPanel() => AffectsMeasure<EventRowPanel>(ColumnsProperty, IsHeaderProperty, HasPlaceProperty);

    public bool HasPlace
    {
        get => GetValue(HasPlaceProperty);
        set => SetValue(HasPlaceProperty, value);
    }

    public bool IsHeader
    {
        get => GetValue(IsHeaderProperty);
        set => SetValue(IsHeaderProperty, value);
    }

    public static EventColumns GetColumns(Control control) => control.GetValue(ColumnsProperty);

    public static void SetColumns(Control control, EventColumns columns) => control.SetValue(ColumnsProperty, columns);

    public static RowPart GetPart(Control control) => control.GetValue(PartProperty);

    public static void SetPart(Control control, RowPart part) => control.SetValue(PartProperty, part);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        HideWhatDoesNotFit();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ColumnsProperty || change.Property == HasPlaceProperty)
        {
            HideWhatDoesNotFit();
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double height = 0, width = double.IsFinite(availableSize.Width) ? availableSize.Width : 400;
        Place(width, (child, _, room) =>
        {
            child.Measure(new Size(room, availableSize.Height));
            height = Math.Max(height, child.DesiredSize.Height);
        });
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Place(finalSize.Width, (child, x, room) => child.Arrange(new Rect(x, 0, room, finalSize.Height)));
        return finalSize;
    }

    private void HideWhatDoesNotFit()
    {
        var columns = GetColumns(this);
        foreach (var child in Children)
        {
            child.SetCurrentValue(IsVisibleProperty, columns.Shows(GetPart(child), IsHeader, HasPlace));
        }
    }

    /// <summary>Goes through the visible parts from left to right. The children must be in the order of <see cref="RowPart"/>, or with the icon first in a header.</summary>
    private void Place(double width, Action<Control, double, double> place)
    {
        var columns = GetColumns(this);
        var filler = columns.Shows(RowPart.Detail, IsHeader, HasPlace) ? RowPart.Detail : RowPart.System;
        double taken = -EventColumns.Gap;
        foreach (var child in Children)
        {
            if (IsPlaced(child))
            {
                taken += EventColumns.Gap + (GetPart(child) == filler ? 0 : columns.WidthOf(GetPart(child)));
            }
        }

        double x = 0;
        foreach (var child in Children)
        {
            if (IsPlaced(child))
            {
                double room = GetPart(child) == filler ? Math.Max(0, width - taken) : columns.WidthOf(GetPart(child));
                place(child, x, room);
                x += room + EventColumns.Gap;
            }
        }
    }

    private static bool IsPlaced(Control child) => child.IsVisible && !(GetPart(child) == RowPart.Value && child is TextBlock { Text: null or "" });
}

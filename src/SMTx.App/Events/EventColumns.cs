using Avalonia;
using Avalonia.Controls;

namespace SMTx.App.Events;

/// <summary>What a row in columns can show.</summary>
public enum RowPart
{
    Time,
    Icon,
    System,

    /// <summary>The kind of event in words.</summary>
    State,

    /// <summary>The ship or the message. It takes the room that is left.</summary>
    Detail,

    /// <summary>The ticker of the alliance that lost it, in lists of kills.</summary>
    Ticker,

    /// <summary>What was lost, in ISK. The detail gets its room if there is nothing in it.</summary>
    Worth,
    Who,
    Distance,
    Actions,
}

/// <summary>
/// Which columns there is room for, and how wide they are. The least important go first, and the system never does. It is worked out once for the whole list, so that
/// the columns of all rows are in line and nothing has to be measured for it.
/// </summary>
/// <param name="Unit">How large text is. 1 is normal.</param>
/// <param name="Button">How wide each of the two buttons at the end is.</param>
/// <param name="Grouped">Events are under the name of their system, and need not repeat it.</param>
public readonly record struct EventColumns(double Unit, bool HasDistance, bool HasDetail, bool HasTime, bool HasState, bool HasWorth, bool HasWho, bool Grouped, bool HasLongTime, double Button = EventColumns.UsualButton, bool HasTicker = false)
{
    public const double Gap = 8, UsualButton = 26;

    /// <param name="width">What a row has, without its padding.</param>
    /// <param name="longTime">The time has "AM" or "PM" in it.</param>
    /// <param name="state">The kind of event is written out. If not, others get its room.</param>
    /// <param name="ticker">The list has a column for tickers. The ISK and the victim then need more room.</param>
    public static EventColumns For(double width, double unit, bool grouped, bool longTime, bool state = true, double button = UsualButton, bool ticker = false)
    {
        // What is left after the icon, the buttons and the name of the system, in units.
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

    /// <param name="hasPlace">Without a system the message takes its place, unless it has room of its own.</param>
    public bool Shows(RowPart part, bool isHeader, bool hasPlace = true) => part switch
    {
        RowPart.Time => HasTime,
        RowPart.System => isHeader || (!Grouped && (hasPlace || HasDetail)),
        RowPart.Detail => HasDetail || (!isHeader && (Grouped || !hasPlace)),
        RowPart.State => HasState,
        RowPart.Ticker => HasTicker,
        RowPart.Worth => HasWorth,
        RowPart.Who => HasWho,
        RowPart.Distance => HasDistance,
        _ => true,
    };

    public double WidthOf(RowPart part) => part switch
    {
        RowPart.Time => (HasLongTime ? LongTime : ShortTime) * Unit,
        RowPart.Icon => IconWidth,
        RowPart.System => (HasWho ? NameWidth + 40 : NameWidth) * Unit,
        RowPart.State => StateWidth * Unit,
        RowPart.Ticker => TickerWidth * Unit,
        RowPart.Worth => 80 * Unit,
        RowPart.Who => 190 * Unit,
        RowPart.Distance => DistanceWidth * Unit,
        RowPart.Actions => 2 * Button,
        _ => 0,
    };
}

/// <summary>Puts the parts of a row in the columns of its list. What there is no room for is hidden, and is in the tooltip of the row.</summary>
public sealed class EventRowPanel : Panel
{
    /// <summary>Set on the list, for all of its rows.</summary>
    public static readonly AttachedProperty<EventColumns> ColumnsProperty =
        AvaloniaProperty.RegisterAttached<EventRowPanel, Control, EventColumns>("Columns", EventColumns.For(400, 1, false, false), inherits: true);

    public static readonly AttachedProperty<RowPart> PartProperty = AvaloniaProperty.RegisterAttached<EventRowPanel, Control, RowPart>("Part");

    /// <summary>It is the name of a group, and starts with its icon.</summary>
    public static readonly StyledProperty<bool> IsHeaderProperty = AvaloniaProperty.Register<EventRowPanel, bool>(nameof(IsHeader));

    /// <summary>The event is in a known system.</summary>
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

    /// <summary>Goes through what is shown from left to right. The children have to be in the order of <see cref="RowPart"/>, or the icon first in a header.</summary>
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

    private static bool IsPlaced(Control child) => child.IsVisible && !(GetPart(child) == RowPart.Worth && child is TextBlock { Text: null or "" });
}

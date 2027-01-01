using Avalonia;
using Avalonia.Controls;

namespace SMTx.App.World;

/// <summary>Sov campaigns, with the time until each one starts.</summary>
public sealed partial class TimerList : UserControl
{
    public static readonly StyledProperty<IReadOnlyList<TimerItem>?> ItemsProperty = AvaloniaProperty.Register<TimerList, IReadOnlyList<TimerItem>?>(nameof(Items));

    /// <summary>Leaves out the text about the state of an active campaign.</summary>
    public static readonly StyledProperty<bool> IsBriefProperty = AvaloniaProperty.Register<TimerList, bool>(nameof(IsBrief));

    /// <summary>Below this width, the countdown goes above the system. At the default text size.</summary>
    private const double Narrow = 300, DefaultTextSize = 14;

    public TimerList() => InitializeComponent();

    public IReadOnlyList<TimerItem>? Items
    {
        get => GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public bool IsBrief
    {
        get => GetValue(IsBriefProperty);
        set => SetValue(IsBriefProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if ((change.Property == BoundsProperty || change.Property == FontSizeProperty) && Bounds.Width > 0)
        {
            double scale = FontSize / DefaultTextSize;
            Classes.Set("stacked", Bounds.Width < Narrow * scale);
            Resources["CountdownColumn"] = 100 * scale;
        }
    }

    /// <summary>The approximate height of a row, to work out how many fit. Active campaigns are slightly taller.</summary>
    public static double RowHeight(double width, double textSize) => (width < Narrow * textSize / DefaultTextSize ? 104 : 74) * textSize / DefaultTextSize;
}

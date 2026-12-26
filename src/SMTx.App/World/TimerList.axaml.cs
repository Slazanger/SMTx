using Avalonia;
using Avalonia.Controls;

namespace SMTx.App.World;

/// <summary>Fights over sovereignty, with how long it takes until each starts.</summary>
public sealed partial class TimerList : UserControl
{
    public static readonly StyledProperty<IReadOnlyList<TimerItem>?> ItemsProperty = AvaloniaProperty.Register<TimerList, IReadOnlyList<TimerItem>?>(nameof(Items));

    /// <summary>Leaves out how a running fight stands in words.</summary>
    public static readonly StyledProperty<bool> IsBriefProperty = AvaloniaProperty.Register<TimerList, bool>(nameof(IsBrief));

    /// <summary>With less room than this the countdown is above the system. For text of the usual size.</summary>
    private const double Narrow = 300, UsualText = 14;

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
            double scale = FontSize / UsualText;
            Classes.Set("stacked", Bounds.Width < Narrow * scale);
            Resources["CountdownColumn"] = 100 * scale;
        }
    }

    /// <summary>About how high a row is, to know how many fit. Running fights take a little more.</summary>
    public static double RowHeight(double width, double textSize) => (width < Narrow * textSize / UsualText ? 104 : 74) * textSize / UsualText;
}

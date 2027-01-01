using Avalonia;
using Avalonia.Controls;

namespace SMTx.App.World;

/// <summary>One sov campaign, with the time until it starts.</summary>
public sealed partial class TimerRow : UserControl
{
    /// <summary>Leaves out the text about the state of an active campaign.</summary>
    public static readonly StyledProperty<bool> IsBriefProperty = AvaloniaProperty.Register<TimerRow, bool>(nameof(IsBrief));

    public TimerRow() => InitializeComponent();

    public bool IsBrief
    {
        get => GetValue(IsBriefProperty);
        set => SetValue(IsBriefProperty, value);
    }
}

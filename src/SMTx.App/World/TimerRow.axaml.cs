using Avalonia;
using Avalonia.Controls;

namespace SMTx.App.World;

/// <summary>One fight over sovereignty, with how long it takes until it starts.</summary>
public sealed partial class TimerRow : UserControl
{
    /// <summary>Leaves out how a running fight stands in words.</summary>
    public static readonly StyledProperty<bool> IsBriefProperty = AvaloniaProperty.Register<TimerRow, bool>(nameof(IsBrief));

    public TimerRow() => InitializeComponent();

    public bool IsBrief
    {
        get => GetValue(IsBriefProperty);
        set => SetValue(IsBriefProperty, value);
    }
}

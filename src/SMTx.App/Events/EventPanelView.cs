using Avalonia;
using Avalonia.Controls;

namespace SMTx.App.Events;

/// <summary>The view of a panel with a toolbar and events. Indicates its available width with the classes "tiny", "narrow" and "wide", which the theme uses
/// to leave out buttons.</summary>
public class EventPanelView : UserControl
{
    private const double Tiny = 300, Narrow = 400, Wide = 640;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty && Bounds.Width > 0)
        {
            Classes.Set("tiny", Bounds.Width < Tiny);
            Classes.Set("narrow", Bounds.Width < Narrow);
            Classes.Set("wide", Bounds.Width >= Wide);
        }
    }
}

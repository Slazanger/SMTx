using Avalonia;
using SMTx.App.Events;

namespace SMTx.App.Characters;

public sealed partial class CharacterPageView : EventPanelView
{
    // For text of the usual size.
    private const double SummaryFrom = 740, UsualText = 14;

    public CharacterPageView() => InitializeComponent();

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty || change.Property == FontSizeProperty)
        {
            Classes.Set("with-summary", Bounds.Width >= SummaryFrom * FontSize / UsualText);
        }
    }
}

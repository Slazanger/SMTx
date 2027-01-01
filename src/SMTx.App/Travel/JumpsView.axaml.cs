using Avalonia;
using SMTx.App.Events;

namespace SMTx.App.Travel;

public sealed partial class JumpsView : EventPanelView
{
    // The largest share of the height that the boxes at the top may take, so that part of the timeline is always visible. The boxes scroll within it.
    private const double SetupShare = 0.55;

    private bool _hasRoom;

    public JumpsView() => InitializeComponent();

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != BoundsProperty || Setup is null || Bounds.Height <= 0)
        {
            return;
        }

        Setup.MaxHeight = Bounds.Height * SetupShare;

        // A panel that starts out wide shows the options straight away. After that it is up to the player.
        if (!_hasRoom && Classes.Contains("wide") && DataContext is JumpsViewModel model)
        {
            (_hasRoom, model.ShowsOptions) = (true, true);
        }
    }
}

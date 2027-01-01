using SMTx.App.Events;

namespace SMTx.App.World;

public sealed partial class SovereigntyView : EventPanelView
{
    public SovereigntyView()
    {
        InitializeComponent();
        OverviewPage.SizeChanged += (_, _) => FitTimers();
        AboveTimers.SizeChanged += (_, _) => FitTimers();
    }

    /// <summary>The overview has as many timers as there is room for below the rest.</summary>
    private void FitTimers()
    {
        if (DataContext is SovereigntyViewModel model && OverviewPage.Bounds is { Width: > 0, Height: > 0 } page)
        {
            model.Timers.NextCount = (int)((page.Height - AboveTimers.Bounds.Height) / TimerList.RowHeight(page.Width, FontSize));
        }
    }
}

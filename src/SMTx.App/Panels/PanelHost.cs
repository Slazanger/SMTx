using Avalonia.Controls;

namespace SMTx.App.Panels;

/// <summary>Shows a panel, and tells it when the player can see it.</summary>
internal static class PanelHost
{
    public static ContentControl Of(PanelViewModel panel)
    {
        var host = new ContentControl { Content = panel };
        host.AttachedToVisualTree += (_, _) => panel.Appear(true);
        host.DetachedFromVisualTree += (_, _) => panel.Appear(false);
        return host;
    }
}

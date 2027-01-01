using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;

namespace SMTx.App.Shell;

public sealed partial class ShellView : UserControl
{
    public ShellView() => InitializeComponent();

    /// <summary>The windows holding panels that were pulled out of this one.</summary>
    public IReadOnlyList<Window> PanelWindows => Layout.PanelWindows;

    /// <summary>Remembers where every panel is.</summary>
    public void SaveLayout() => Layout.Save();

    // Whatever a button in a flyout does, the flyout can then close. Its command runs after this, and needs the data that goes with the flyout.
    private void OnPicked(object? sender, RoutedEventArgs e)
    {
        if (e.Source is Button and not ToggleButton && (sender as Control)?.FindLogicalAncestorOfType<Popup>() is { } popup)
        {
            Dispatcher.UIThread.Post(() => popup.IsOpen = false);
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        FindKey.Text = (TopLevel.GetTopLevel(this) as MainWindow)?.FindGesture.ToString("p", null);
    }
}

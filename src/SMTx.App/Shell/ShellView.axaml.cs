using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace SMTx.App.Shell;

public sealed partial class ShellView : UserControl
{
    public ShellView() => InitializeComponent();

    /// <summary>The windows with panels that were pulled out of this one.</summary>
    public IReadOnlyList<Window> PanelWindows => Layout.PanelWindows;

    /// <summary>Remembers where every panel is.</summary>
    public void SaveLayout() => Layout.Save();

    private void OnSwitched(object? sender, RoutedEventArgs e) => SwitchButton.Flyout?.Hide();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        FindKey.Text = (TopLevel.GetTopLevel(this) as MainWindow)?.FindGesture.ToString("p", null);
    }
}

using Avalonia.Controls;

namespace SMTx.App.Companion;

/// <summary>The whole app on platforms without windows.</summary>
public sealed partial class MainView : UserControl
{
    public MainView() => InitializeComponent();
}

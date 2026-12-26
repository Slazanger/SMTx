using Avalonia.Controls;

namespace SMTx.App.Regions;

/// <summary>Only makes sense inside a <see cref="RegionsView"/>, whose panel does what its buttons say.</summary>
public sealed partial class RegionInspectorView : UserControl
{
    public RegionInspectorView() => InitializeComponent();
}

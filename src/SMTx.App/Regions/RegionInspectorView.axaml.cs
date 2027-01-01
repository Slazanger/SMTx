using Avalonia.Controls;

namespace SMTx.App.Regions;

/// <summary>Only makes sense inside a <see cref="RegionsView"/>, whose panel carries out the actions of its buttons.</summary>
public sealed partial class RegionInspectorView : UserControl
{
    public RegionInspectorView() => InitializeComponent();
}

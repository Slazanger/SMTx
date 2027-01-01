using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using SMTx.App.Resources;

namespace SMTx.App.Panels;

/// <summary>Opens the options for the panel that contains it.</summary>
public sealed class OptionsButton : Button
{
    public OptionsButton()
    {
        Content = new PathIcon { Data = Geometry.Parse(Icons.Preferences), Width = 14, Height = 14 };
        Background = Brushes.Transparent;
        BorderThickness = new(0);
        ToolTip.SetTip(this, Strings.Options);
        AutomationProperties.SetName(this, Strings.Options);
    }

    protected override Type StyleKeyOverride => typeof(Button);
}

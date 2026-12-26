using Avalonia.Controls;
using Avalonia.Controls.Templates;
using SMTx.App.Panels;

namespace SMTx.App.Options;

public sealed partial class OptionsView : UserControl
{
    public OptionsView()
    {
        InitializeComponent();
        PageHost.ContentTemplate = new FuncDataTemplate<PanelViewModel>((page, _) => page is null ? null : PanelHost.Of(page));
    }
}

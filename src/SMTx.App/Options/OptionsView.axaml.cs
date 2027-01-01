using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using SMTx.App.Panels;

namespace SMTx.App.Options;

public sealed partial class OptionsView : UserControl
{
    // These apply to text of the default size.
    private const double ListFrom = 480, DefaultTextSize = 14;

    public OptionsView()
    {
        InitializeComponent();
        PageHost.ContentTemplate = new FuncDataTemplate<PanelViewModel>((page, _) => page is null ? null : PanelHost.Of(page));
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if ((change.Property == BoundsProperty || change.Property == FontSizeProperty) && Bounds.Width > 0)
        {
            Classes.Set("portrait", Bounds.Width < ListFrom * FontSize / DefaultTextSize);
        }
    }
}

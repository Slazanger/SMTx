using Avalonia;
using Avalonia.Controls;

namespace SMTx.App.Characters;

public sealed partial class CharacterWindowView : UserControl
{
    // For normal-sized text.
    private const double SidebarFrom = 640, NarrowestSidebar = 200, WidestSidebar = 280, DefaultTextSize = 14;

    public CharacterWindowView() => InitializeComponent();

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if ((change.Property == BoundsProperty || change.Property == FontSizeProperty) && Bounds.Width > 0)
        {
            double scale = FontSize / DefaultTextSize;
            Classes.Set("portrait", Bounds.Width < SidebarFrom * scale);
            Sidebar.Width = Math.Clamp(Bounds.Width * 0.3, NarrowestSidebar * scale, WidestSidebar * scale);
        }
    }
}

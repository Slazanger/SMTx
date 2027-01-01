using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace SMTx.App.World;

/// <summary>
/// Everybody who holds systems in a region: in columns, or on two lines each when there is too little room.
/// A click selects an owner, a double click or Enter shows them on the map.
/// </summary>
public sealed partial class OwnerTable : UserControl
{
    public static readonly StyledProperty<IReadOnlyList<OwnerItem>?> ItemsProperty = AvaloniaProperty.Register<OwnerTable, IReadOnlyList<OwnerItem>?>(nameof(Items));

    public static readonly StyledProperty<OwnerItem?> SelectedOwnerProperty = AvaloniaProperty.Register<OwnerTable, OwnerItem?>(nameof(SelectedOwner), defaultBindingMode: BindingMode.TwoWay);

    // At the default text size.
    private const double Wide = 560, DefaultTextSize = 14;

    public OwnerTable()
    {
        InitializeComponent();
        List.DoubleTapped += (_, e) =>
        {
            if (e.Source is Visual visual && visual.FindAncestorOfType<Button>(includeSelf: true) is null)
            {
                (visual.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext as OwnerItem)?.Show.Execute(null);
            }
        };
        List.AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
    }

    public IReadOnlyList<OwnerItem>? Items
    {
        get => GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public OwnerItem? SelectedOwner
    {
        get => GetValue(SelectedOwnerProperty);
        set => SetValue(SelectedOwnerProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if ((change.Property == BoundsProperty || change.Property == FontSizeProperty) && Bounds.Width > 0)
        {
            double scale = FontSize / DefaultTextSize;
            Classes.Set("wide", Bounds.Width >= Wide * scale);

            // The icons do not scale with the text, but everything next to them does.
            Classes.Set("tight", Bounds.Width < 160 + (90 * scale));
            Resources["StandingColumn"] = 100 * scale;
            Resources["SystemsColumn"] = 60 * scale;
            Resources["ShareColumn"] = 110 * scale;
            Resources["PercentColumn"] = 44 * scale;
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        // A button in a row handles the key itself.
        if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None && (e.Source as Visual)?.FindAncestorOfType<Button>(includeSelf: true) is null && List.SelectedItem is OwnerItem owner)
        {
            owner.Show.Execute(null);
            e.Handled = true;
        }
    }
}

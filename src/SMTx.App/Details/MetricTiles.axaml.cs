using Avalonia;
using Avalonia.Controls;

namespace SMTx.App.Details;

/// <summary>A few numbers side by side, or in two rows if there is not enough room.</summary>
public sealed partial class MetricTiles : UserControl
{
    public static readonly StyledProperty<IReadOnlyList<Metric>?> ItemsProperty = AvaloniaProperty.Register<MetricTiles, IReadOnlyList<Metric>?>(nameof(Items));

    public static readonly StyledProperty<int> ColumnsProperty = AvaloniaProperty.Register<MetricTiles, int>(nameof(Columns), 2);

    /// <summary>The minimum width of a tile, as a multiple of the text height.</summary>
    private const double TileWidth = 6.5;

    public MetricTiles() => InitializeComponent();

    public IReadOnlyList<Metric>? Items
    {
        get => GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public int Columns
    {
        get => GetValue(ColumnsProperty);
        private set => SetValue(ColumnsProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if ((change.Property == BoundsProperty || change.Property == FontSizeProperty || change.Property == ItemsProperty) && Bounds.Width > 0)
        {
            // With four columns, five tiles would leave one alone in the second row.
            int fit = (int)(Bounds.Width / (TileWidth * FontSize));
            Columns = Items?.Count == 5 ? fit >= 5 ? 5 : fit >= 3 ? 3 : 2 : fit >= 4 ? 4 : 2;
        }
    }
}

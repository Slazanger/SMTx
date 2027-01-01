using Avalonia;
using Avalonia.Controls;

namespace SMTx.App.Details;

/// <summary>A few numbers beside each other, or in two rows where there is too little room for that.</summary>
public sealed partial class MetricTiles : UserControl
{
    public static readonly StyledProperty<IReadOnlyList<Metric>?> ItemsProperty = AvaloniaProperty.Register<MetricTiles, IReadOnlyList<Metric>?>(nameof(Items));

    public static readonly StyledProperty<int> ColumnsProperty = AvaloniaProperty.Register<MetricTiles, int>(nameof(Columns), 2);

    /// <summary>How wide a tile has to be, in heights of the text.</summary>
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
            // Five would leave one alone in a second row of four.
            int fit = (int)(Bounds.Width / (TileWidth * FontSize));
            Columns = Items?.Count == 5 ? fit >= 5 ? 5 : fit >= 3 ? 3 : 2 : fit >= 4 ? 4 : 2;
        }
    }
}

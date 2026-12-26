using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using SMTx.App.Events;
using SMTx.App.Resources;

namespace SMTx.App.World;

public sealed partial class ConflictsView : EventPanelView
{
    /// <summary>How many summaries are beside each other: one, two or four.</summary>
    public static readonly StyledProperty<int> TileColumnsProperty = AvaloniaProperty.Register<ConflictsView, int>(nameof(TileColumns), 2);

    /// <summary>How many bars of an insurgency are beside each other: one or two.</summary>
    public static readonly StyledProperty<int> PairColumnsProperty = AvaloniaProperty.Register<ConflictsView, int>(nameof(PairColumns), 1);

    // How wide a summary has to be and the padding of a tab, for text of the usual size.
    private const double TileWidth = 150, PairWidth = 420, TabPadding = 16, UsualText = 14;

    public ConflictsView()
    {
        InitializeComponent();
        Fit();
    }

    public int TileColumns
    {
        get => GetValue(TileColumnsProperty);
        set => SetValue(TileColumnsProperty, value);
    }

    public int PairColumns
    {
        get => GetValue(PairColumnsProperty);
        set => SetValue(PairColumnsProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty || change.Property == FontSizeProperty)
        {
            Fit();
        }
    }

    private void Fit()
    {
        if (Tabs is null || Bounds.Width <= 0)
        {
            return;
        }

        double width = Bounds.Width, scale = FontSize / UsualText;
        SetCurrentValue(TileColumnsProperty, width >= 4 * TileWidth * scale ? 4 : width >= 2 * TileWidth * scale ? 2 : 1);
        SetCurrentValue(PairColumnsProperty, width >= PairWidth * scale ? 2 : 1);

        // Each tab gets a part of the room that suits its name.
        var texts = Tabs.Children.OfType<ContentControl>().Select(tab => tab.Content).OfType<TextBlock>().ToList();
        var widths = texts.Select(text => TabPadding + new FormattedText(text.Text ?? "", Strings.Culture, FlowDirection.LeftToRight, new Typeface(text.FontFamily), text.FontSize, null).Width).ToList();
        for (int i = 0; i < widths.Count; i++)
        {
            Tabs.ColumnDefinitions[i].Width = new GridLength(widths[i], GridUnitType.Star);
        }

        bool hasRoom = width >= widths.Sum();
        Tabs.IsVisible = hasRoom;
        TabChoice.IsVisible = !hasRoom;
    }
}

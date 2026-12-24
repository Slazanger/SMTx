using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using SkiaSharp;

namespace SMTx.App.World;

/// <summary>One thing in a list of news: where and what, with a coloured edge that repeats what the text says.</summary>
/// <param name="Show">What a click on it does.</param>
/// <param name="Open">A button of its own. Null for none.</param>
/// <param name="Pick">Another button. Null for none.</param>
/// <param name="Progress">From 0 to 1. Null for none.</param>
public sealed record Row(string Title, string Text, SKColor Colour, ICommand Show, string? Side = null, string? OpenName = null, ICommand? Open = null, double? Progress = null, string? PickName = null, ICommand? Pick = null)
{
    public bool HasOpen => Open is not null;

    public bool HasPick => Pick is not null;

    public bool HasProgress => Progress is not null;

    public double ProgressValue => Progress ?? 0;
}

public sealed partial class RowList : UserControl
{
    public static readonly StyledProperty<IReadOnlyList<Row>?> ItemsProperty = AvaloniaProperty.Register<RowList, IReadOnlyList<Row>?>(nameof(Items));

    public RowList() => InitializeComponent();

    public IReadOnlyList<Row>? Items
    {
        get => GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }
}

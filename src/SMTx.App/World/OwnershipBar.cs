using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.VisualTree;

namespace SMTx.App.World;

/// <summary>A bar representing all systems of a region, with a segment for each owner in their colour. The empty part has no known owner.</summary>
public sealed class OwnershipBar : Control
{
    public static readonly StyledProperty<IReadOnlyList<OwnerItem>?> ItemsProperty = AvaloniaProperty.Register<OwnershipBar, IReadOnlyList<OwnerItem>?>(nameof(Items));

    public static readonly StyledProperty<IBrush?> BackgroundProperty = Border.BackgroundProperty.AddOwner<OwnershipBar>();

    /// <summary>The gap between two owners, left out if a segment is too small for it.</summary>
    private const double Gap = 1;

    // The items being watched for colour changes. Empty while the bar is not visible.
    private IReadOnlyList<OwnerItem> _watched = [];

    static OwnershipBar() => AffectsRender<OwnershipBar>(ItemsProperty, BackgroundProperty);

    public IReadOnlyList<OwnerItem>? Items
    {
        get => GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public IBrush? Background
    {
        get => GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Watch(Items ?? []);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Watch([]);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ItemsProperty && this.IsAttachedToVisualTree())
        {
            Watch(Items ?? []);
        }
    }

    private void Watch(IReadOnlyList<OwnerItem> items)
    {
        foreach (var item in _watched)
        {
            item.PropertyChanged -= OnItemChanged;
        }

        _watched = items;
        foreach (var item in _watched)
        {
            item.PropertyChanged += OnItemChanged;
        }
    }

    // The colour comes from the logo, which may arrive later.
    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(OwnerItem.Colour))
        {
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        using var clip = context.PushClip(new RoundedRect(new Rect(Bounds.Size), 2));
        if (Background is { } background)
        {
            context.FillRectangle(background, new Rect(Bounds.Size));
        }

        double x = 0;
        foreach (var owner in Items ?? [])
        {
            double width = owner.Facts.Share * Bounds.Width;
            var colour = owner.Colour;
            context.FillRectangle(new ImmutableSolidColorBrush(Color.FromRgb(colour.Red, colour.Green, colour.Blue)), new Rect(x, 0, width > 2 * Gap ? width - Gap : width, Bounds.Height));
            x += width;
        }
    }
}

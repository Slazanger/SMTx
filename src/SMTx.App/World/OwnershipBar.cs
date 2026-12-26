using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace SMTx.App.World;

/// <summary>One bar for all systems of a region, with a part for each owner in their colour. What stays empty has no known owner.</summary>
public sealed class OwnershipBar : Control
{
    public static readonly StyledProperty<IReadOnlyList<OwnerItem>?> ItemsProperty = AvaloniaProperty.Register<OwnershipBar, IReadOnlyList<OwnerItem>?>(nameof(Items));

    public static readonly StyledProperty<IBrush?> BackgroundProperty = Border.BackgroundProperty.AddOwner<OwnershipBar>();

    /// <summary>Between two owners, unless a part is too small for it.</summary>
    private const double Gap = 1;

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
            var colour = owner.Facts.Colour;
            context.FillRectangle(new ImmutableSolidColorBrush(Color.FromRgb(colour.Red, colour.Green, colour.Blue)), new Rect(x, 0, width > 2 * Gap ? width - Gap : width, Bounds.Height));
            x += width;
        }
    }
}

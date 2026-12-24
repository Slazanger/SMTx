using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;

namespace SMTx.App.Regions;

public sealed partial class RegionsView : UserControl
{
    private const double NameSize = 17, FactionSize = 12, NormalTextSize = 14, SmallestNameSize = 11;

    public RegionsView()
    {
        InitializeComponent();
        Scroller.SizeChanged += (_, _) => Fit();
        Hint.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBlock.FontSizeProperty)
            {
                Fit();
            }
        };
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Lines.Children.Clear();
        Boxes.Children.Clear();
        if (DataContext is not RegionsViewModel model)
        {
            return;
        }

        foreach (var link in model.Links)
        {
            var line = new Line { StartPoint = Middle(link.A), EndPoint = Middle(link.B) };
            line.BindClass("linked", CompiledBinding.Create((RegionLink l) => l.IsLinked, link), null!);
            Lines.Children.Add(line);
        }

        foreach (var item in model.Items)
        {
            var box = new Button { Command = item.Show, Content = Texts(item) };
            box.Classes.Add("region");
            box.BindClass("linked", CompiledBinding.Create((RegionItem i) => i.IsLinked, item), null!);
            box.BindClass("current", CompiledBinding.Create((RegionItem i) => i.IsCurrent, item), null!);
            AutomationProperties.SetName(box, item.Name);
            Canvas.SetLeft(box, item.X);
            Canvas.SetTop(box, item.Y);
            box.PointerEntered += (_, _) => model.PointTo(item);
            box.PointerExited += (_, _) => model.PointTo(null);
            box.GotFocus += (_, _) => model.PointTo(item);
            box.LostFocus += (_, _) => model.PointTo(null);

            // Buttons let some of what is behind them through. The lines should end at the box.
            var back = new Border { Width = RegionsLayout.BoxWidth, Height = RegionsLayout.BoxHeight, CornerRadius = new CornerRadius(3) };
            back[!Border.BackgroundProperty] = new DynamicResourceExtension("SystemControlBackgroundAltHighBrush");
            Canvas.SetLeft(back, item.X);
            Canvas.SetTop(back, item.Y);
            Boxes.Children.Add(back);
            Boxes.Children.Add(box);
            var stripe = new Border { Width = 6, Height = RegionsLayout.BoxHeight, CornerRadius = new CornerRadius(3, 0, 0, 3), IsHitTestVisible = false };
            stripe.Bind(Border.BackgroundProperty, CompiledBinding.Create((RegionItem i) => i.Edge, item, converter: Converters.Brush));
            Canvas.SetLeft(stripe, item.X);
            Canvas.SetTop(stripe, item.Y);
            Boxes.Children.Add(stripe);
        }
    }

    /// <summary>Shows everything at once, but never with names too small for the chosen text size. Then it scrolls.</summary>
    private void Fit()
    {
        double wide = Scroller.Bounds.Width - Picture.Margin.Left - Picture.Margin.Right, high = Scroller.Bounds.Height - Picture.Margin.Top - Picture.Margin.Bottom;
        double all = Math.Min(wide / RegionsLayout.Width, high / RegionsLayout.Height);
        double scale = Math.Max(all, SmallestNameSize / NameSize * Hint.FontSize / NormalTextSize);
        (Picture.Width, Picture.Height) = (RegionsLayout.Width * scale, RegionsLayout.Height * scale);
    }

    private static Point Middle(RegionItem item) => new(item.X + (RegionsLayout.BoxWidth / 2), item.Y + (RegionsLayout.BoxHeight / 2));

    // The sizes are fixed, because the whole picture is scaled.
    private static StackPanel Texts(RegionItem item)
    {
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(new TextBlock { Text = item.Name, FontSize = NameSize, FontWeight = FontWeight.SemiBold, TextAlignment = TextAlignment.Center });
        var detail = new TextBlock { FontSize = FactionSize, Opacity = 0.7, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        detail.Bind(TextBlock.TextProperty, CompiledBinding.Create((RegionItem i) => i.Detail, item));
        detail.Bind(IsVisibleProperty, CompiledBinding.Create((RegionItem i) => i.Detail, item, converter: Avalonia.Data.Converters.ObjectConverters.IsNotNull));
        texts.Children.Add(detail);
        return texts;
    }
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace SMTx.App.Panels;

/// <summary>
/// Controls in one row. When there is not enough room for all, the least important go, and what stands in for them comes. How much room they need is measured, so it works for every
/// language and text size. If even the most important ones do not fit, they go on in another row, so nothing is ever cut off.
/// Do not bind the visibility of a control right in the row, as the row sets it. Put a panel around it.
/// </summary>
public sealed class OverflowRow : Avalonia.Controls.Panel
{
    /// <summary>0 for what is always there. Of the others, the highest go first.</summary>
    public static readonly AttachedProperty<int> RankProperty = AvaloniaProperty.RegisterAttached<OverflowRow, Control, int>("Rank");

    /// <summary>The control is only there while those of this rank are not.</summary>
    public static readonly AttachedProperty<int> InsteadOfProperty = AvaloniaProperty.RegisterAttached<OverflowRow, Control, int>("InsteadOf");

    /// <summary>The control takes what is left of the row. It needs no more than its MinWidth.</summary>
    public static readonly AttachedProperty<bool> FillsProperty = AvaloniaProperty.RegisterAttached<OverflowRow, Control, bool>("Fills");

    public static readonly StyledProperty<double> SpacingProperty = AvaloniaProperty.Register<OverflowRow, double>(nameof(Spacing), 4);

    public static readonly StyledProperty<double> LineSpacingProperty = AvaloniaProperty.Register<OverflowRow, double>(nameof(LineSpacing), 4);

    // How wide those are that are not there now.
    private readonly Dictionary<Control, double> _hidden = [];
    private readonly List<List<Control>> _lines = [];
    private double _width = double.NaN, _fontSize;

    static OverflowRow() => AffectsMeasure<OverflowRow>(SpacingProperty, LineSpacingProperty);

    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    public double LineSpacing
    {
        get => GetValue(LineSpacingProperty);
        set => SetValue(LineSpacingProperty, value);
    }

    public static int GetRank(Control control) => control.GetValue(RankProperty);

    public static void SetRank(Control control, int value) => control.SetValue(RankProperty, value);

    public static int GetInsteadOf(Control control) => control.GetValue(InsteadOfProperty);

    public static void SetInsteadOf(Control control, int value) => control.SetValue(InsteadOfProperty, value);

    public static bool GetFills(Control control) => control.GetValue(FillsProperty);

    public static void SetFills(Control control, bool value) => control.SetValue(FillsProperty, value);

    protected override Size MeasureOverride(Size availableSize)
    {
        double fontSize = Avalonia.Controls.Documents.TextElement.GetFontSize(this);
        if (availableSize.Width != _width || fontSize != _fontSize)
        {
            // Their texts may have changed too while nobody measured them.
            _hidden.Clear();
            (_width, _fontSize) = (availableSize.Width, fontSize);
        }

        int kept = Children.Count == 0 ? 0 : Children.Max(GetRank);
        while (kept > 0 && WidthWith(kept) > availableSize.Width)
        {
            kept--;
        }

        foreach (var child in Children)
        {
            bool isThere = IsIn(child, kept);
            if (isThere != child.IsVisible)
            {
                child.IsVisible = isThere;
            }
        }

        return Fold(availableSize.Width);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double y = 0;
        foreach (var line in _lines)
        {
            double height = line.Max(child => child.DesiredSize.Height), x = 0;
            double rest = Math.Max(0, finalSize.Width - WidthOf(line));
            foreach (var child in line)
            {
                double width = GetFills(child) ? child.MinWidth + rest : Math.Min(child.DesiredSize.Width, finalSize.Width);
                child.Arrange(new Rect(x, y, width, height));
                x += Step(width);
            }

            y += height + LineSpacing;
        }

        return finalSize;
    }

    private static bool IsIn(Control child, int kept) => GetRank(child) <= kept && (GetInsteadOf(child) is 0 || GetInsteadOf(child) > kept);

    private double WidthWith(int kept) => Math.Max(0, Children.Where(child => IsIn(child, kept)).Sum(child => Step(Natural(child))) - Spacing);

    private double WidthOf(List<Control> line) => Math.Max(0, line.Sum(child => Step(GetFills(child) ? child.MinWidth : child.DesiredSize.Width)) - Spacing);

    // What is empty, such as a panel around something hidden, leaves no gap.
    private double Step(double width) => width > 0 ? width + Spacing : 0;

    private double Natural(Control child)
    {
        if (GetFills(child))
        {
            return child.MinWidth;
        }

        if (!child.IsVisible)
        {
            if (_hidden.TryGetValue(child, out double known))
            {
                return known;
            }

            child.IsVisible = true;
        }

        child.Measure(Size.Infinity);
        return _hidden[child] = child.DesiredSize.Width;
    }

    private Size Fold(double available)
    {
        _lines.Clear();
        double x = 0;
        foreach (var child in Children.Where(child => child.IsVisible))
        {
            child.Measure(new Size(GetFills(child) ? child.MinWidth : available, double.PositiveInfinity));
            double width = GetFills(child) ? child.MinWidth : child.DesiredSize.Width;
            if (_lines.Count == 0 || (width > 0 && x + width > available + 0.5))
            {
                _lines.Add([]);
                x = 0;
            }

            _lines[^1].Add(child);
            x += Step(width);
        }

        double height = 0, widest = 0;
        foreach (var line in _lines)
        {
            double wide = WidthOf(line);
            if (double.IsFinite(available))
            {
                foreach (var child in line.Where(GetFills))
                {
                    child.Measure(new Size(child.MinWidth + Math.Max(0, available - wide), double.PositiveInfinity));
                }
            }

            height += line.Max(child => child.DesiredSize.Height) + LineSpacing;
            widest = Math.Max(widest, wide);
        }

        return new Size(widest, Math.Max(0, height - LineSpacing));
    }
}

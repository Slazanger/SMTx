using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.VisualTree;
using SMTx.App.Panels;
using SMTx.App.Resources;

namespace SMTx.App.Workspaces;

/// <summary>
/// A small picture of the main window. Each group of tabs is a box with its panels, which can be selected or dragged elsewhere.
/// The lines between groups can be dragged too.
/// </summary>
public sealed class LayoutPicture : UserControl
{
    private const double Line = 6, FarEnough = 5;
    private readonly List<(int[] Path, Control Box)> _areas = [];
    private readonly List<(SavedArea Group, Button MoveHere)> _targets = [];
    private WorkspacePlaces? _places;
    private string? _shape;
    private Border _main = new();
    private Canvas _above = new();
    private (string Id, Point From)? _pressed;
    private bool _isDragging;
    private LayoutDrop? _drop;

    public LayoutPicture()
    {
        // Handle the press before the buttons do, because they do not pass it on.
        AddHandler(PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, OnReleased, RoutingStrategies.Tunnel);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Follow(this.IsAttachedToVisualTree());
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Follow(true);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Follow(false);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (ReferenceEquals(e.Source, this))
        {
            StopDragging();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_isDragging && e.Key == Key.Escape)
        {
            StopDragging();
            e.Handled = true;
        }
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e) =>
        _pressed = e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && (e.Source as Visual)?.FindAncestorOfType<ToggleButton>(includeSelf: true)?.Tag is string id
            ? (id, e.GetPosition(_main)) : null;

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (_pressed is not { } pressed || _places is null)
        {
            return;
        }

        var point = e.GetPosition(_main);
        if (!_isDragging)
        {
            if (Math.Max(Math.Abs(point.X - pressed.From.X), Math.Abs(point.Y - pressed.From.Y)) < FarEnough)
            {
                return;
            }

            // Capturing the pointer takes it from the button, so this no longer counts as a click.
            _isDragging = true;
            e.Pointer.Capture(this);
            Cursor = new Cursor(StandardCursorType.DragMove);
        }

        _drop = LayoutDrop.At(point, pressed.Id, _places.IsMainPanel(pressed.Id), _places.Layout, [.. _areas.Select(area => (area.Path, RectOf(area.Box)))],
            [.. Chips().Where(chip => chip.Tag is string).Select(chip => ((string)chip.Tag!, RectOf(chip)))]);
        ShowDrop(point, pressed.Id);
        e.Handled = true;
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        var (wasDragging, drop) = (_isDragging, _drop);
        StopDragging();
        if (wasDragging)
        {
            e.Pointer.Capture(null);
            e.Handled = true;
            if (drop is not null)
            {
                _places?.Drop(drop.Apply);
            }
        }
    }

    private void StopDragging()
    {
        (_pressed, _isDragging, _drop) = (null, false, null);
        _above.Children.Clear();
        Cursor = null;
    }

    /// <summary>Marks where the panel would go, and shows its name next to the pointer.</summary>
    private void ShowDrop(Point point, string id)
    {
        _above.Children.Clear();
        if (_drop is { Preview: var preview })
        {
            var mark = new Border { Width = preview.Width, Height = preview.Height, CornerRadius = new CornerRadius(3), Opacity = 0.5 };
            mark[!Border.BackgroundProperty] = new DynamicResourceExtension("AccentPrimary");
            Put(mark, preview.Position);
        }

        var name = new Border { Padding = new Thickness(6, 3), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Child = new TextBlock { Text = _places!.PanelsIn([id]).FirstOrDefault()?.Name } };
        name[!Border.BackgroundProperty] = new DynamicResourceExtension("ElevatedSurface");
        name[!Border.BorderBrushProperty] = new DynamicResourceExtension("AccentPrimary");
        Put(name, default);

        // Next to the pointer, but never cut off.
        name.Measure(Size.Infinity);
        Canvas.SetLeft(name, Math.Clamp(point.X + 12, 0, Math.Max(_main.Bounds.Width - name.DesiredSize.Width, 0)));
        Canvas.SetTop(name, Math.Clamp(point.Y + 12, 0, Math.Max(_main.Bounds.Height - name.DesiredSize.Height, 0)));

        void Put(Control control, Point place)
        {
            Canvas.SetLeft(control, place.X);
            Canvas.SetTop(control, place.Y);
            _above.Children.Add(control);
        }
    }

    private Rect RectOf(Control control) => control.TranslatePoint(default, _main) is { } corner ? new Rect(corner, control.Bounds.Size) : default;

    private void Follow(bool isShown)
    {
        _places?.Changed -= Refresh;
        _places = isShown ? DataContext as WorkspacePlaces : null;
        if (_places is not null)
        {
            _places.Changed += Refresh;
            _shape = null;
            Refresh();
        }
    }

    private void Refresh()
    {
        if (_places!.Shape is var shape && shape != _shape)
        {
            _shape = shape;
            bool hadKeyboard = IsKeyboardFocusWithin;
            Make();
            if (hadKeyboard)
            {
                // The button that was pressed no longer exists.
                Chips().FirstOrDefault(chip => (string?)chip.Tag == _places.Chosen)?.Focus();
            }
        }

        foreach (var chip in Chips())
        {
            chip.IsChecked = (string?)chip.Tag == _places.Chosen;
        }

        foreach (var (group, moveHere) in _targets)
        {
            moveHere.IsVisible = _places.CanMoveTo(group);
        }
    }

    private IEnumerable<ToggleButton> Chips() => this.GetLogicalDescendants().OfType<ToggleButton>();

    private void Make()
    {
        StopDragging();
        _targets.Clear();
        _areas.Clear();
        _main = new Border { Height = 340, Child = Area(_places!.Layout.Main, []) };
        _above = new Canvas { IsHitTestVisible = false };
        var all = new StackPanel { Spacing = 6, Children = { new Grid { Children = { _main, _above } } } };
        if (_places.Away is { Count: > 0 } away)
        {
            all.Children.Add(new TextBlock { Text = Strings.PlacesAway, TextWrapping = TextWrapping.Wrap });
            all.Children.Add(Row(away, null));
        }

        Content = all;
    }

    private Control Area(SavedArea area, int[] path)
    {
        if (area.Kind == AreaKind.Tabs)
        {
            var box = Group(area);
            _areas.Add((path, box));
            return box;
        }

        var inside = area.Areas ?? [];
        bool isRow = area.Kind == AreaKind.Row;
        var grid = new Grid();
        _areas.Add((path, grid));
        for (int i = 0; i < inside.Count; i++)
        {
            if (i > 0)
            {
                Add(new GridLength(Line), 0);
                var line = new GridSplitter { ResizeDirection = isRow ? GridResizeDirection.Columns : GridResizeDirection.Rows, Background = Brushes.Transparent };
                line.DragCompleted += (_, _) => Resize();
                line.KeyUp += (_, e) =>
                {
                    if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down)
                    {
                        Resize();
                    }
                };
                Put(line, (2 * i) - 1);
            }

            Add(new GridLength(Math.Max(inside[i].Share, 0.01), GridUnitType.Star), 24);
            Put(Area(inside[i], [.. path, i]), 2 * i);
        }

        return grid;

        void Add(GridLength length, double least)
        {
            if (isRow)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition(length) { MinWidth = least });
            }
            else
            {
                grid.RowDefinitions.Add(new RowDefinition(length) { MinHeight = least });
            }
        }

        void Put(Control control, int place)
        {
            if (isRow)
            {
                Grid.SetColumn(control, place);
            }
            else
            {
                Grid.SetRow(control, place);
            }

            grid.Children.Add(control);
        }

        void Resize()
        {
            var lengths = isRow ? grid.ColumnDefinitions.Select(column => column.Width) : grid.RowDefinitions.Select(row => row.Height);
            _places?.Resize(path, [.. lengths.Where(length => length.IsStar).Select(length => length.Value)]);
        }
    }

    private Border Group(SavedArea group)
    {
        int index = _targets.Count;
        var moveHere = new Button { Padding = new Thickness(6, 4), Content = Icon(Icons.Add) };
        ToolTip.SetTip(moveHere, Strings.PlacesMoveHere);
        var ids = _places!.PanelsIn(group.Panels ?? []);

        // Tells screen reader users which group this is.
        AutomationProperties.SetName(moveHere, $"{Strings.PlacesMoveHere}: {(ids.Count > 0 ? string.Join(", ", ids.Select(panel => panel.Name)) : (index + 1).ToString(CultureInfo.InvariantCulture))}");
        moveHere.Click += (_, _) => _places?.MoveTo(index);
        _targets.Add((group, moveHere));
        var box = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Child = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = Row(ids, group.Front, moveHere) },
        };
        box[!Border.BackgroundProperty] = new DynamicResourceExtension("PanelBackground");
        box[!Border.BorderBrushProperty] = new DynamicResourceExtension("DefaultBorder");
        return box;
    }

    private WrapPanel Row(IEnumerable<PlacedPanel> panels, string? front, Button? moveHere = null)
    {
        var row = new WrapPanel { ItemSpacing = 4, LineSpacing = 4, Margin = new Thickness(4), VerticalAlignment = VerticalAlignment.Top };
        if (moveHere is not null)
        {
            // First, so that it is visible however many panels there are.
            row.Children.Add(moveHere);
        }

        row.Children.AddRange(panels.Select(panel => Chip(panel, panel.Id == front)));

        return row;
    }

    private ToggleButton Chip(PlacedPanel panel, bool isFront)
    {
        // In a narrow group the name is shortened, but the icon stays.
        var name = new TextBlock { Text = panel.Name, TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = isFront ? FontWeight.Bold : FontWeight.Normal };
        Grid.SetColumn(name, 1);
        var chip = new ToggleButton
        {
            Tag = panel.Id,
            Padding = new Thickness(6, 4),
            Content = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 5, Children = { Icon(panel.Icon), name } },
        };
        ToolTip.SetTip(chip, panel.Name);
        AutomationProperties.SetName(chip, panel.Name);
        chip.Click += (_, _) => _places?.Choose(panel.Id);
        return chip;
    }

    private static PathIcon Icon(string shape) => new() { Width = 12, Height = 12, Data = Geometry.Parse(shape) };
}

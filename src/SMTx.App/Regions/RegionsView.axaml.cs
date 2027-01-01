using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SMTx.App.Events;
using SMTx.App.Panels;
using SMTx.App.World;

namespace SMTx.App.Regions;

public sealed partial class RegionsView : EventPanelView
{
    /// <summary>Smaller than the space reserved by the layout, so that lines are visible between neighbours. The centres stay where they are.</summary>
    public const double NodeWidth = 176, NodeHeight = 45;

    private const double NameSize = 16, DetailSize = 12, NormalTextSize = 14, SmallestNameSize = 11;
    private const double MaxScale = 2.5, WheelStep = 1.15, CardGap = 8, SideBySide = 700, MinMapWidth = 220, SplitterSize = 5;

    private const double BarHeight = 3, BarRoom = NodeWidth - 2 - 4;

    private static readonly FuncValueConverter<double?, double> BarLength = new(share => (share ?? 0) * BarRoom);

    // The bar takes its space from the text.
    private static readonly FuncValueConverter<double?, Thickness> TextMargin = new(share => new Thickness(11, 0, 8, share is null ? 0 : BarHeight));

    private RegionsViewModel? _model;
    private RegionItem? _byKeyboard;

    // The zoom level chosen by the player. Null for the size that keeps names readable, or that fits.
    private double? _chosen;

    // Everything is visible, however small the names become.
    private bool _isWhole;
    private double _scale = 1, _pinchedFrom;
    private (Point Pointer, Vector Offset)? _drag;
    private bool _isBeside, _hasStarted;

    public RegionsView()
    {
        InitializeComponent();
        Scroller.SizeChanged += (_, _) => Fit();
        Scroller.ScrollChanged += (_, _) => PlacePreview();
        PreviewCard.SizeChanged += (_, _) => PlacePreview();
        Scroller.AddHandler(PointerWheelChangedEvent, OnWheel, RoutingStrategies.Tunnel);
        Boxes.AddHandler(PointerPressedEvent, OnBoxPressed, RoutingStrategies.Tunnel);
        Boxes.AddHandler(KeyDownEvent, OnBoxKey, RoutingStrategies.Tunnel);
        Boxes.AddHandler(ContextRequestedEvent, OnMenu, RoutingStrategies.Tunnel);
        Backdrop.PointerPressed += OnBackdropPressed;
        Backdrop.PointerMoved += OnBackdropMoved;
        Backdrop.PointerReleased += (_, _) => EndDrag();
        Backdrop.PointerCaptureLost += (_, _) => EndDrag();
        Backdrop.GestureRecognizers.Add(new PinchGestureRecognizer());
        Backdrop.AddHandler(PinchEvent, OnPinch);
        Backdrop.AddHandler(PinchEndedEvent, (_, _) => _pinchedFrom = 0);
        Splitter.DragCompleted += (_, _) => KeepWidth();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Listen(DataContext as RegionsViewModel);
        Draw();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Listen(DataContext as RegionsViewModel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        // The panel can outlive its view, for example when it moves to another window.
        Listen(null);
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == FontSizeProperty)
        {
            Fit();
            Arrange(again: true);
        }
        else if (change.Property == BoundsProperty)
        {
            Arrange(again: false);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e.Key == Key.Escape && _model is { HasSelection: true } model)
        {
            model.Selected = null;
            e.Handled = true;
        }
    }

    private static T? Above<T>(object? source) where T : Control => (source as Visual)?.FindAncestorOfType<T>(includeSelf: true);

    private static RegionItem? ItemAt(object? source) => Above<Button>(source)?.Tag as RegionItem;

    private void Listen(RegionsViewModel? model)
    {
        if (model == _model)
        {
            return;
        }

        if (_model is { } before)
        {
            before.PropertyChanged -= OnModelChanged;
            before.Found -= Reveal;
            before.PointTo(null);
        }

        _model = model;
        if (model is not null)
        {
            model.PropertyChanged += OnModelChanged;
            model.Found += Reveal;
            Classes.Set("focus", model.IsFocused);
            TakeRouteColour();
            ShowPreview();
            PlaceCard();
            Arrange(again: true);
        }
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(RegionsViewModel.Preview):
                ShowPreview();
                break;
            case nameof(RegionsViewModel.Card):
                PlaceCard();
                break;
            case nameof(RegionsViewModel.IsFocused):
                Classes.Set("focus", _model!.IsFocused);
                break;
            case nameof(RegionsViewModel.ShowsInspector):
                Arrange(again: true);
                KeepInView();
                break;
            case nameof(RegionsViewModel.RouteColour):
                TakeRouteColour();
                break;
        }
    }

    private void TakeRouteColour() => Resources["RouteBrush"] = Converters.Brush.Convert(_model!.RouteColour, typeof(IBrush), null, System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Creates all boxes and lines once. After that only their classes change.</summary>
    private void Draw()
    {
        Lines.Children.Clear();
        Boxes.Children.Clear();
        if (DataContext is not RegionsViewModel model)
        {
            return;
        }

        foreach (var link in model.Links)
        {
            var line = new Line { StartPoint = new Point(link.A.CentreX, link.A.CentreY), EndPoint = new Point(link.B.CentreX, link.B.CentreY) };
            line.Classes.Add("link");
            line.BindClass("linked", CompiledBinding.Create((RegionLink l) => l.IsLinked, link), null!);
            line.BindClass("selected", CompiledBinding.Create((RegionLink l) => l.IsSelected, link), null!);
            line.BindClass("near", CompiledBinding.Create((RegionLink l) => l.IsNear, link), null!);
            line.BindClass("dim", CompiledBinding.Create((RegionLink l) => l.IsDim, link), null!);
            line.BindClass("route", CompiledBinding.Create((RegionLink l) => l.IsRoute, link), null!);
            Lines.Children.Add(line);
        }

        var menu = (MenuFlyout)Resources["RegionMenu"]!;
        foreach (var item in model.Items)
        {
            var box = new Button { Content = Texts(item), Tag = item, ContextFlyout = menu };
            box.Classes.Add("region");
            box.BindClass("linked", CompiledBinding.Create((RegionItem i) => i.IsLinked, item), null!);
            box.BindClass("near", CompiledBinding.Create((RegionItem i) => i.IsNear, item), null!);
            box.BindClass("selected", CompiledBinding.Create((RegionItem i) => i.IsSelected, item), null!);
            box.BindClass("dim", CompiledBinding.Create((RegionItem i) => i.IsDim, item), null!);
            AutomationProperties.SetName(box, item.Name);
            box.Bind(AutomationProperties.HelpTextProperty, CompiledBinding.Create((RegionItem i) => i.Detail, item));
            Canvas.SetLeft(box, item.CentreX - (NodeWidth / 2));
            Canvas.SetTop(box, item.CentreY - (NodeHeight / 2));
            box.Click += (_, _) => model.Activate(item);
            box.PointerEntered += (_, e) =>
            {
                // A finger cannot hover. Selecting a region shows the same things.
                if (e.Pointer.Type != PointerType.Touch)
                {
                    model.PointTo(item);
                }
            };
            box.PointerExited += (_, _) => model.PointTo(null);
            box.GotFocus += (_, e) =>
            {
                if (e.NavigationMethod is NavigationMethod.Tab or NavigationMethod.Directional)
                {
                    _byKeyboard = item;
                    model.PointTo(item);
                }
            };
            box.LostFocus += (_, _) =>
            {
                if (_byKeyboard == item)
                {
                    _byKeyboard = null;
                    model.PointTo(null);
                }
            };
            Boxes.Children.Add(box);
        }
    }

    // The sizes are fixed, because the whole picture is scaled.
    private static Grid Texts(RegionItem item)
    {
        var edge = new Border { Width = 4, HorizontalAlignment = HorizontalAlignment.Left };
        edge.Bind(Border.BackgroundProperty, CompiledBinding.Create((RegionItem i) => i.Edge, item, converter: Converters.Brush));

        var here = new PathIcon { Data = Converters.Shape(Icons.Locate), Width = 12, Height = 12, Margin = new Thickness(4, 0, 0, 0) };
        here[!ForegroundProperty] = new DynamicResourceExtension("AccentPrimary");
        here.Bind(IsVisibleProperty, CompiledBinding.Create((RegionItem i) => i.IsCurrent, item));
        DockPanel.SetDock(here, Avalonia.Controls.Dock.Right);
        var name = new DockPanel { Children = { here, new TextBlock { Text = item.Name, FontSize = NameSize, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis } } };

        var empire = new Border { Width = 7, Height = 7, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };
        empire.Bind(Border.BackgroundProperty, CompiledBinding.Create((RegionItem i) => i.Empire, item, converter: Converters.Brush));
        empire.Bind(IsVisibleProperty, CompiledBinding.Create((RegionItem i) => i.Empire, item, converter: Avalonia.Data.Converters.ObjectConverters.IsNotNull));
        var value = Small(CompiledBinding.Create((RegionItem i) => i.Value, item));
        value.Margin = new Thickness(6, 0, 0, 0);
        DockPanel.SetDock(value, Avalonia.Controls.Dock.Right);
        var detail = Small(CompiledBinding.Create((RegionItem i) => i.Detail, item));
        detail.Bind(StandingLook.MarkProperty, CompiledBinding.Create((RegionItem i) => i.Mark, item));
        var second = new DockPanel { Children = { empire, value, detail } };
        // Without the second line, the name has the whole box to itself.
        second.Bind(IsVisibleProperty, CompiledBinding.Create((RegionItem i) => i.Detail, item, converter: Avalonia.Data.Converters.ObjectConverters.IsNotNull));
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { name, second } };

        // It compares the counts of all regions. The number itself is above it.
        var bar = new Border { Height = BarHeight, HorizontalAlignment = HorizontalAlignment.Left };
        bar.Bind(Border.BackgroundProperty, CompiledBinding.Create((RegionItem i) => i.Edge, item, converter: Converters.Brush));
        bar.Bind(WidthProperty, CompiledBinding.Create((RegionItem i) => i.Share, item, converter: BarLength));
        var track = new Border { Child = bar, Height = BarHeight, Margin = new Thickness(edge.Width, 0, 0, 0), VerticalAlignment = VerticalAlignment.Bottom };
        track.Classes.Add("bar");
        track[!Border.BackgroundProperty] = new DynamicResourceExtension("DefaultBorder");
        track.Bind(IsVisibleProperty, CompiledBinding.Create((RegionItem i) => i.Share, item, converter: Avalonia.Data.Converters.ObjectConverters.IsNotNull));
        texts.Bind(MarginProperty, CompiledBinding.Create((RegionItem i) => i.Share, item, converter: TextMargin));
        return new Grid { Children = { edge, track, texts } };
    }

    /// <summary>Text of the second line.</summary>
    private static TextBlock Small(CompiledBinding text)
    {
        var block = new TextBlock { FontSize = DetailSize, LineHeight = 15, TextTrimming = TextTrimming.CharacterEllipsis };
        block[!ForegroundProperty] = new DynamicResourceExtension("SecondaryText");
        block.Bind(TextBlock.TextProperty, text);
        return block;
    }

    /// <summary>Shows everything at once, unless that would make names too small for the chosen text size. In that case the map scrolls. The player can choose another size.</summary>
    private void Fit()
    {
        double wide = Scroller.Bounds.Width - Picture.Margin.Left - Picture.Margin.Right, high = Scroller.Bounds.Height - Picture.Margin.Top - Picture.Margin.Bottom;
        if (wide <= 0 || high <= 0)
        {
            return;
        }

        double all = Math.Min(wide / RegionsLayout.Width, high / RegionsLayout.Height);
        double readable = Math.Max(all, SmallestNameSize / NameSize * FontSize / NormalTextSize);
        _scale = _isWhole ? all : _chosen is { } chosen ? Math.Clamp(chosen, all, Math.Max(MaxScale, all)) : readable;
        (Picture.Width, Picture.Height) = (RegionsLayout.Width * _scale, RegionsLayout.Height * _scale);
        if (!_hasStarted && _model is { } model)
        {
            // If the map is larger than the panel, its corner is not a useful place to start.
            _hasStarted = true;
            Dispatcher.UIThread.Post(() => Center(model.Selected ?? model.Items.FirstOrDefault(item => item.IsCurrent)), DispatcherPriority.Loaded);
        }

        PlaceCard();
        PlacePreview();
    }

    /// <summary>Changes the zoom level while keeping the given point of the map in place.</summary>
    /// <param name="at">In <see cref="Scroller"/>.</param>
    private void Zoom(double scale, Point at)
    {
        var place = Scroller.TranslatePoint(at, World);
        (_isWhole, _chosen) = (false, scale);
        Fit();
        _chosen = _scale;
        Scroller.UpdateLayout();
        if (place is { } point && World.TranslatePoint(point, Scroller) is { } now)
        {
            Scroller.Offset += now - at;
        }
    }

    private void OnFit(object? sender, RoutedEventArgs e)
    {
        (_isWhole, _chosen) = (true, null);
        Fit();
    }

    private void OnWheel(object? sender, PointerWheelEventArgs e)
    {
        // With Shift, or when the wheel moves sideways, it scrolls as it does everywhere else.
        if (e.KeyModifiers == KeyModifiers.Shift || e.Delta.Y == 0)
        {
            return;
        }

        Zoom(_scale * Math.Pow(WheelStep, e.Delta.Y), e.GetPosition(Scroller));
        e.Handled = true;
    }

    private void OnPinch(object? sender, PinchEventArgs e)
    {
        if (_pinchedFrom == 0)
        {
            _pinchedFrom = _scale;
        }

        Zoom(_pinchedFrom * e.Scale, Backdrop.TranslatePoint(e.ScaleOrigin, Scroller) ?? default);
        e.Handled = true;
    }

    // Touch scrolling is built in. Dragging with a mouse has to be handled here.
    private void OnBackdropPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Pointer.Type != PointerType.Touch && (e.Properties.IsLeftButtonPressed || e.Properties.IsMiddleButtonPressed))
        {
            _drag = (e.GetPosition(Scroller), Scroller.Offset);
            e.Pointer.Capture(Backdrop);
            Backdrop.Cursor = new Cursor(StandardCursorType.SizeAll);
        }
    }

    private void OnBackdropMoved(object? sender, PointerEventArgs e)
    {
        if (_drag is { } drag)
        {
            var offset = drag.Offset - (e.GetPosition(Scroller) - drag.Pointer);
            Scroller.Offset = new Vector(
                Math.Clamp(offset.X, 0, Math.Max(0, Scroller.Extent.Width - Scroller.Viewport.Width)), Math.Clamp(offset.Y, 0, Math.Max(0, Scroller.Extent.Height - Scroller.Viewport.Height)));
        }
    }

    private void EndDrag()
    {
        _drag = null;
        Backdrop.Cursor = null;
    }

    private void OnBoxPressed(object? sender, PointerPressedEventArgs e)
    {
        // The first click has already selected or opened it.
        if (e.ClickCount == 2 && e.Properties.IsLeftButtonPressed && _model is { ClickOpens: false } model && ItemAt(e.Source) is { } item && item == model.Selected)
        {
            model.Open(item);
            e.Handled = true;
        }
    }

    private void OnBoxKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _model is { ClickOpens: false } model && ItemAt(e.Source) is { } item && item == model.Selected)
        {
            model.Open(item);
            e.Handled = true;
        }
    }

    private void OnMenu(object? sender, ContextRequestedEventArgs e)
    {
        if (ItemAt(e.Source) is { } item)
        {
            _model!.Selected = item;
        }
    }

    private void OnFindOpened(object? sender, EventArgs e)
    {
        FindBox.Focus();
        FindBox.SelectAll();
    }

    /// <summary>Scrolls to a region that was found by name.</summary>
    private void Reveal(RegionItem item)
    {
        FindButton.Flyout!.Hide();
        Center(item);
        Boxes.Children.FirstOrDefault(box => box.Tag == item)?.Focus();
    }

    /// <summary>Scrolls until a region is in the middle, or as close to it as possible. Null for the middle of the map.</summary>
    private void Center(RegionItem? item)
    {
        Scroller.UpdateLayout();
        var middle = item is null ? new Point(RegionsLayout.Width / 2, RegionsLayout.Height / 2) : new Point(item.CentreX, item.CentreY);
        if (World.TranslatePoint(middle, Scroller) is { } at)
        {
            Scroller.Offset += at - new Point(Scroller.Viewport.Width / 2, Scroller.Viewport.Height / 2);
        }

        PlaceCard();
    }

    /// <summary>The inspector takes space from the map. The region it describes should not be pushed out of view.</summary>
    private void KeepInView()
    {
        UpdateLayout();
        if (_model?.Selected is { } selected && PlaceOf(selected) is { } box && !new Rect(Area.Bounds.Size).Contains(box))
        {
            Center(selected);
        }
    }

    private Rect? PlaceOf(RegionItem item)
    {
        var corner = new Point(item.CentreX - (NodeWidth / 2), item.CentreY - (NodeHeight / 2));
        return World.TranslatePoint(corner, Area) is { } from && World.TranslatePoint(corner + new Point(NodeWidth, NodeHeight), Area) is { } to ? new Rect(from, to) : null;
    }

    private void ShowPreview()
    {
        PreviewContent.Content = _model?.Preview;
        PreviewCard.IsVisible = _model?.Preview is not null;
        PlacePreview();
    }

    /// <summary>Places the preview beside the region where there is room, and only covers the region if there is no room anywhere.</summary>
    private void PlacePreview()
    {
        if (_model?.Preview is not { } preview || PlaceOf(preview.Region) is not { } box)
        {
            return;
        }

        PreviewCard.Measure(Size.Infinity);
        var (size, room) = (PreviewCard.DesiredSize, Area.Bounds.Size);
        double x = Within(box.X, size.Width, room.Width), y = Within(box.Y, size.Height, room.Height);
        Point[] places = [new(box.Right + CardGap, y), new(box.X - CardGap - size.Width, y), new(x, box.Bottom + CardGap), new(x, box.Y - CardGap - size.Height)];
        var place = places.Where(at => new Rect(room).Contains(new Rect(at, size))).Cast<Point?>().FirstOrDefault() ?? new Point(Within(box.Right + CardGap, size.Width, room.Width), y);
        Canvas.SetLeft(PreviewCard, place.X);
        Canvas.SetTop(PreviewCard, place.Y);

        static double Within(double at, double size, double room) => Math.Max(0, Math.Min(at, room - size));
    }

    /// <summary>Places the card in the corner farthest from the selected region.</summary>
    private void PlaceCard()
    {
        if (_model?.Card is { } card && PlaceOf(card.Region) is { } box)
        {
            SelectedCard.HorizontalAlignment = box.Center.X < Area.Bounds.Width / 2 ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            SelectedCard.VerticalAlignment = box.Center.Y < Area.Bounds.Height / 2 ? VerticalAlignment.Bottom : VerticalAlignment.Top;
        }
    }

    /// <summary>Places the inspector beside the map, or below it if the panel is too narrow.</summary>
    private void Arrange(bool again)
    {
        if (_model is not { } model || Bounds.Width <= 0)
        {
            return;
        }

        double text = FontSize / NormalTextSize;
        bool beside = Bounds.Width >= SideBySide * text;
        if (!again && beside == _isBeside && Body.ColumnDefinitions.Count > 0)
        {
            return;
        }

        _isBeside = beside;
        bool shows = model.ShowsInspector;
        var columns = new ColumnDefinitions { new ColumnDefinition(GridLength.Star) { MinWidth = beside ? MinMapWidth : 0 } };
        var rows = new RowDefinitions { new RowDefinition(new GridLength(55, GridUnitType.Star)) };
        if (shows && beside)
        {
            columns.Add(new ColumnDefinition(GridLength.Auto));
            columns.Add(new ColumnDefinition(new GridLength(Math.Min(model.InspectorWidth * text, Bounds.Width - MinMapWidth - SplitterSize))) { MinWidth = RegionsSettings.MinWidth });
        }
        else if (shows)
        {
            rows.Add(new RowDefinition(GridLength.Auto));
            rows.Add(new RowDefinition(new GridLength(45, GridUnitType.Star)));
        }

        (Body.ColumnDefinitions, Body.RowDefinitions) = (columns, rows);

        // A grid only updates the positions of its children when one of them moves, so they are moved back while the inspector is closed.
        foreach (var (side, index) in new (Control, int)[] { (Splitter, 1), (InspectorSide, 2) })
        {
            Grid.SetColumn(side, shows && beside ? index : 0);
            Grid.SetRow(side, shows && !beside ? index : 0);
        }

        Splitter.ResizeDirection = beside ? GridResizeDirection.Columns : GridResizeDirection.Rows;
        (Splitter.Width, Splitter.Height) = beside ? (SplitterSize, double.NaN) : (double.NaN, SplitterSize);
    }

    private void KeepWidth()
    {
        if (_isBeside && _model is { ShowsInspector: true } model)
        {
            model.InspectorWidth = InspectorSide.Bounds.Width / (FontSize / NormalTextSize);
        }
    }
}

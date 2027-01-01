using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Shell;

namespace SMTx.App.Companion;

/// <summary>The fixed layouts for phones, tablets and browsers. The width decides, not the device: one pane with tabs at the bottom, or two with tabs at the
/// top.</summary>
public sealed partial class CompanionView : UserControl
{
    // For normal-sized text.
    private const double TwoPanesFrom = 700, NarrowestPage = 340, WidestPage = 460, DefaultTextSize = 14;

    /// <summary>How much of the map the sheet covers when small and when large. It closes when dragged below the minimum.</summary>
    internal const double SmallSheet = 0.45, LargeSheet = 0.92, MinSheet = 0.25;

    private CompanionViewModel? _model;
    private object? _shown;
    private double _sheet = SmallSheet;
    private (double Y, double Height)? _drag;
    private bool _dragged;

    public CompanionView()
    {
        InitializeComponent();
        MapHost.AddHandler(TappedEvent, OnMapTapped, RoutingStrategies.Bubble, handledEventsToo: true);
        PageHead.PointerPressed += OnHeadPressed;
        PageHead.PointerMoved += OnHeadMoved;
        PageHead.PointerReleased += OnHeadReleased;
        PageHead.PointerCaptureLost += (_, _) => _drag = null;
        SizeButton.Click += (_, _) => Resize(_sheet < LargeSheet ? LargeSheet : SmallSheet);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        TopLevel.GetTopLevel(this)?.AddHandler(TopLevel.BackRequestedEvent, OnBackRequested);
        if (DataContext is ShellViewModel { Companion: { } model })
        {
            _model = model;
            model.Changed += Place;
            Measure();
            Place();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        (e.RootVisual as TopLevel ?? TopLevel.GetTopLevel(this))?.RemoveHandler(TopLevel.BackRequestedEvent, OnBackRequested);
        if (_model is not null)
        {
            _model.Changed -= Place;
            _model = null;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if ((change.Property == BoundsProperty || change.Property == FontSizeProperty) && _model is not null)
        {
            Measure();
        }
    }

    private void Measure()
    {
        if (Bounds.Width <= 0)
        {
            return;
        }

        double scale = FontSize / DefaultTextSize;
        _model!.IsWide = Bounds.Width >= TwoPanesFrom * scale;
        PageFrame.Width = _model.Place == PagePlace.Beside ? Math.Clamp(Bounds.Width * 0.4, NarrowestPage * scale, WidestPage * scale) : double.NaN;
        SizeSheet();
    }

    private void Place()
    {
        var model = _model!;
        var place = model.Place;
        (TopTabs.IsVisible, BottomBar.IsVisible) = (model.IsWide, !model.IsWide);

        // A map that is not visible requests nothing and draws nothing.
        if (model.IsMapShown != (MapHost.Content is not null))
        {
            MapHost.Content = model.IsMapShown ? PanelHost.Of(model.Map) : null;
        }

        object? page = model.Page;
        if (page != _shown)
        {
            _shown = page;
            _sheet = SmallSheet;
            PageHost.Content = page is PanelViewModel panel ? PanelHost.Of(panel) : page;
        }

        PageFrame.IsVisible = place != PagePlace.Nowhere;
        Grid.SetColumn(PageFrame, place == PagePlace.Beside ? 1 : 0);
        PageFrame.BorderThickness = place switch { PagePlace.Beside => new(1, 0, 0, 0), PagePlace.Sheet => new(0, 1, 0, 0), _ => default };
        PageFrame.VerticalAlignment = place == PagePlace.Sheet ? VerticalAlignment.Bottom : VerticalAlignment.Stretch;
        (Grip.IsVisible, SizeButton.IsVisible) = (place == PagePlace.Sheet, place == PagePlace.Sheet);
        PageHead.Cursor = place == PagePlace.Sheet ? new Cursor(StandardCursorType.SizeNorthSouth) : null;

        // Otherwise, a tab leads back to the map.
        CloseButton.IsVisible = place is PagePlace.Beside or PagePlace.Sheet;
        Measure();
        if (place == PagePlace.Sheet)
        {
            KeepSelectionVisible();
        }
    }

    private void SizeSheet()
    {
        bool isSheet = _model!.Place == PagePlace.Sheet;
        PageFrame.Height = isSheet ? Math.Max(Body.Bounds.Height, 1) * _sheet : double.NaN;
        bool isLarge = _sheet >= LargeSheet;
        SizeIcon.RenderTransform = isLarge ? null : new ScaleTransform(1, -1);
        AutomationProperties.SetName(SizeButton, isLarge ? Strings.CompanionSmaller : Strings.CompanionLarger);
    }

    private void Resize(double share)
    {
        _sheet = share;
        SizeSheet();
    }

    /// <summary>Keeps the tapped system visible above its own details.</summary>
    private void KeepSelectionVisible()
    {
        if (_model?.Map is MapViewModel map && MapHost.FindDescendantOfType<MapControl>() is { } control && control.TranslatePoint(default, Body) is { } corner)
        {
            map.Navigator.KeepSelectionVisible((float)((Body.Bounds.Height * (1 - _sheet)) - corner.Y));
        }
    }

    // Posted so that it runs after the map has handled the tap, whichever handler comes first.
    private void OnMapTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is MapControl)
        {
            Dispatcher.UIThread.Post(() => _model?.OnMapTapped());
        }
    }

    private void OnBackRequested(object? sender, RoutedEventArgs e) => e.Handled = _model?.GoBack() == true;

    private void OnHeadPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_model?.Place == PagePlace.Sheet)
        {
            (_drag, _dragged) = ((e.GetPosition(Body).Y, PageFrame.Bounds.Height), false);
            e.Pointer.Capture(PageHead);
            e.Handled = true;
        }
    }

    private void OnHeadMoved(object? sender, PointerEventArgs e)
    {
        if (_drag is { } drag)
        {
            double up = drag.Y - e.GetPosition(Body).Y;
            _dragged |= Math.Abs(up) > 6;
            if (_dragged)
            {
                Resize(Math.Clamp((drag.Height + up) / Math.Max(Body.Bounds.Height, 1), 0.05, LargeSheet));
            }
        }
    }

    private void OnHeadReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_drag is null)
        {
            return;
        }

        _drag = null;
        e.Pointer.Capture(null);
        if (!_dragged)
        {
            Resize(_sheet < LargeSheet ? LargeSheet : SmallSheet);
        }
        else if (_sheet < MinSheet)
        {
            _model?.Show(null);
        }
        else
        {
            Resize(_sheet > (SmallSheet + LargeSheet) / 2 ? LargeSheet : SmallSheet);
        }
    }
}

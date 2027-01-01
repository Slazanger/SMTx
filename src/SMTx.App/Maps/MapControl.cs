using System.Collections.Concurrent;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Threading;
using SkiaSharp;
using SMTx.Map;

namespace SMTx.App.Maps;

/// <summary>Shows a <see cref="MapNavigator"/> and turns pointer and keyboard input into map movements. Draws only when something has changed.</summary>
#pragma warning disable CA1001 // Controls are not disposed of: the renderer is released when the map leaves the window.
public sealed class MapControl : Control
#pragma warning restore CA1001
{
    public static readonly StyledProperty<MapNavigator?> NavigatorProperty = AvaloniaProperty.Register<MapControl, MapNavigator?>(nameof(Navigator));

    public static readonly StyledProperty<MapTheme> MapThemeProperty = AvaloniaProperty.Register<MapControl, MapTheme>(nameof(MapTheme), MapTheme.Dark);

    /// <summary>Draws no background, so that whatever is behind the map shows through.</summary>
    public static readonly StyledProperty<bool> IsSeeThroughProperty = AvaloniaProperty.Register<MapControl, bool>(nameof(IsSeeThrough));

    /// <summary>The name of the region in the middle of the map. Empty while the map shows region names itself.</summary>
    public static readonly DirectProperty<MapControl, string> RegionNameProperty = AvaloniaProperty.RegisterDirect<MapControl, string>(nameof(RegionName), map => map.RegionName);

    // A finger is never completely still.
    private const double DragStart = 4, FingerDragStart = 10;
    private const float WheelStep = 1.25f, KeyStep = 80;

    private static readonly Cursor HandCursor = new(StandardCursorType.Hand);

    // Often enough to look smooth, with much less work than redrawing on every frame of the screen.
    private static readonly TimeSpan BetweenSteps = TimeSpan.FromMilliseconds(50);
    private const float SecondsPerRun = 1.4f;

    private readonly DispatcherTimer _motion;
    private RendererOwner? _renderer;
    private Point? _pressed;
    private MapScene? _pressedOn;
    private Point _last;
    private bool _dragging, _frameAsked;
    private readonly Fingers _fingers = new();

    static MapControl()
    {
        AffectsRender<MapControl>(NavigatorProperty, MapThemeProperty, IsSeeThroughProperty);
        FocusableProperty.OverrideDefaultValue<MapControl>(true);
        ClipToBoundsProperty.OverrideDefaultValue<MapControl>(true);
    }

    public MapControl() => _motion = new DispatcherTimer(BetweenSteps, DispatcherPriority.Background, (_, _) => InvalidateVisual()) { IsEnabled = false };

    /// <summary>Whether dots are running along the route or the jump bridges, so that the map is redrawn continuously.</summary>
    public bool IsAnimated => _motion.IsEnabled;

    /// <summary>Raised on the render thread after each frame, with the time the frame took. For measuring only.</summary>
    public event Action<FrameTimes, GRContext?>? FrameDrawn;

    public MapNavigator? Navigator
    {
        get => GetValue(NavigatorProperty);
        set => SetValue(NavigatorProperty, value);
    }

    public bool IsSeeThrough
    {
        get => GetValue(IsSeeThroughProperty);
        set => SetValue(IsSeeThroughProperty, value);
    }

    public string RegionName
    {
        get;
        private set => SetAndRaise(RegionNameProperty, ref field, value);
    }
        = "";

    public MapTheme MapTheme
    {
        get => GetValue(MapThemeProperty);
        set => SetValue(MapThemeProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (Navigator is not { } navigator || _renderer is null || Bounds.Width < 1 || Bounds.Height < 1)
        {
            return;
        }

        float pixelScale = (float)(TopLevel.GetTopLevel(this)?.RenderScaling ?? 1);
        context.Custom(new DrawOperation(this, _renderer, navigator.CreateFrame(MapTheme, pixelScale, Phase) with { IsSeeThrough = IsSeeThrough }, new Rect(Bounds.Size)));
    }

    // Based on the clock, so that a slow computer shows fewer steps rather than slower dots.
    private float Phase => _motion.IsEnabled ? (float)(Stopwatch.GetElapsedTime(0).TotalSeconds / SecondsPerRun % 1) : 0;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == NavigatorProperty)
        {
            if (change.OldValue is MapNavigator before)
            {
                before.Changed -= OnNavigatorChanged;
            }

            // Only while the map is visible, so that its navigator does not keep a closed panel alive.
            if (change.NewValue is MapNavigator now && _renderer is not null)
            {
                Connect(now);
            }
        }
        else if (change.Property == BoundsProperty)
        {
            Navigator?.Resize(new SKSize((float)Bounds.Width, (float)Bounds.Height));
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _renderer = new RendererOwner();
        if (Navigator is { } navigator)
        {
            Connect(navigator);
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (Navigator is { } navigator)
        {
            navigator.Changed -= OnNavigatorChanged;
        }

        _motion.Stop();
        _renderer?.Dispose();
        _renderer = null;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        if (e.Pointer.Type == PointerType.Touch)
        {
            _fingers.Press(e.Pointer.Id, e.GetPosition(this));
            if (_fingers.Count > 1)
            {
                // Two fingers move and zoom the map, and never select a system.
                (_pressed, _dragging) = (null, true);
                e.Pointer.Capture(this);
                e.Handled = true;
                return;
            }
        }

        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || e.GetCurrentPoint(this).Properties.IsMiddleButtonPressed)
        {
            _pressed = _last = e.GetPosition(this);
            _pressedOn = Navigator?.Scene;
            _dragging = false;
            e.Pointer.Capture(this);
            e.Handled = true;
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (Navigator is not { } navigator)
        {
            return;
        }

        var position = e.GetPosition(this);
        if (e.Pointer.Type == PointerType.Touch && _fingers.Count > 1)
        {
            if (_fingers.Move(e.Pointer.Id, position) is { } pinch)
            {
                navigator.PanBy((float)pinch.Moved.X, (float)pinch.Moved.Y);
                navigator.PinchBy((float)pinch.Factor, Pixel(pinch.Middle));
            }

            return;
        }

        _fingers.Move(e.Pointer.Id, position);
        if (_pressed is { } pressed)
        {
            _dragging |= Point.Distance(position, pressed) > (e.Pointer.Type == PointerType.Touch ? FingerDragStart : DragStart);
            if (_dragging)
            {
                navigator.PanBy((float)(position.X - _last.X), (float)(position.Y - _last.Y));
                _last = position;
            }
        }
        else if (e.Pointer.Type != PointerType.Touch)
        {
            int system = navigator.SystemAt(Pixel(position));
            navigator.Hover(system);
            Cursor = system < 0 && navigator.ExitAt(Pixel(position)) is not null ? HandCursor : Cursor.Default;
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_pressed is not null && !_dragging && e.InitialPressMouseButton == MouseButton.Left && Navigator is { } navigator

            // A double click may have opened another region, with something else under the pointer.
            && navigator.Scene == _pressedOn)
        {
            var pixel = Pixel(e.GetPosition(this));
            int system = navigator.SystemAt(pixel);
            if (system < 0 && navigator.ExitAt(pixel) is { } beyond)
            {
                navigator.ShowSystem(beyond);
            }
            else
            {
                navigator.Select(system < 0 ? null : navigator.Scene.Systems[system].Id);
            }
        }

        _pressed = null;
        e.Pointer.Capture(null); // also lifts the finger, if it was captured
        LiftFinger(e.Pointer);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _pressed = null;
        LiftFinger(e.Pointer);
    }

    /// <summary>The remaining finger continues to move the map from its current position.</summary>
    private void LiftFinger(IPointer pointer)
    {
        if (_fingers.Release(pointer.Id) && _fingers.Only is { } left)
        {
            (_pressed, _last, _dragging) = (left, left, true);
        }
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Navigator?.Hover(-1);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        Navigator?.ZoomBy(MathF.Pow(WheelStep, (float)e.Delta.Y), Pixel(e.GetPosition(this)));
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Navigator is not { } navigator || e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Shift))
        {
            return;
        }

        e.Handled = true;
        var middle = new SKPoint((float)Bounds.Width / 2, (float)Bounds.Height / 2);
        switch (e.Key)
        {
            case Key.Left: navigator.PanBy(KeyStep, 0); break;
            case Key.Right: navigator.PanBy(-KeyStep, 0); break;
            case Key.Up: navigator.PanBy(0, KeyStep); break;
            case Key.Down: navigator.PanBy(0, -KeyStep); break;
            case Key.OemPlus or Key.Add: navigator.ZoomBy(WheelStep, middle); break;
            case Key.OemMinus or Key.Subtract: navigator.ZoomBy(1 / WheelStep, middle); break;
            case Key.Home: navigator.ShowAll(); break;
            default: e.Handled = false; break;
        }
    }

    private static SKPoint Pixel(Point point) => new((float)point.X, (float)point.Y);

    private void Connect(MapNavigator navigator)
    {
        navigator.Changed -= OnNavigatorChanged;
        navigator.Changed += OnNavigatorChanged;
        navigator.Resize(new SKSize((float)Bounds.Width, (float)Bounds.Height));
    }

    private void OnNavigatorChanged()
    {
        _motion.IsEnabled = Navigator?.Travel.Moves == true && _renderer is not null;
        InvalidateVisual();
        RegionName = Navigator is { RegionInView: { } region } shown ? shown.Scene.Data[region].Name.In(shown.Geometry.Text.Language) : "";
        if (Navigator is { Moving: true } && !_frameAsked && TopLevel.GetTopLevel(this) is { } top)
        {
            _frameAsked = true;
            top.RequestAnimationFrame(now =>
            {
                _frameAsked = false;
                Navigator?.Advance(now);
            });
        }
    }

    /// <summary>
    /// The renderer is used by the render thread and disposed of by the UI thread, so both go through a lock. Its images are on the
    /// graphics card, which only the render thread may touch, so they wait until the next time any map is drawn.
    /// </summary>
    private sealed class RendererOwner : IDisposable
    {
        private static readonly ConcurrentQueue<MapRenderer> Discarded = [];
        private readonly Lock _lock = new();
        private readonly MapRenderer _renderer = new();
        private bool _disposed, _onGpu;

        public FrameTimes? Draw(SKCanvas canvas, GRContext? gpu, MapFrame frame, SKSize view)
        {
            while (Discarded.TryDequeue(out var old))
            {
                old.Dispose();
            }

            lock (_lock)
            {
                if (_disposed)
                {
                    return null;
                }

                _onGpu |= gpu is not null;

                _renderer.Draw(canvas, gpu, frame, view);
                return _renderer.LastTimes;
            }
        }

        public void Dispose()
        {
            lock (_lock)
            {
                if (!_disposed)
                {
                    _disposed = true;
                    if (_onGpu)
                    {
                        Discarded.Enqueue(_renderer);
                    }
                    else
                    {
                        _renderer.Dispose();
                    }
                }
            }
        }
    }

    private sealed class DrawOperation(MapControl owner, RendererOwner renderer, MapFrame frame, Rect bounds) : ICustomDrawOperation
    {
        public Rect Bounds => bounds;

        public void Dispose()
        {
        }

        public bool HitTest(Point p) => bounds.Contains(p);

        public bool Equals(ICustomDrawOperation? other) => false;

        public void Render(ImmediateDrawingContext context)
        {
            // Without Skia there is nothing to draw on, for example in tests without a window.
            if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature)
            {
                return;
            }

            using var lease = feature.Lease();
            var canvas = lease.SkCanvas;

            // Avalonia leaves it to custom drawing code to apply opacity.
            if (lease.CurrentOpacity < 1)
            {
                using var strength = new SKPaint { Color = SKColors.White.WithAlpha((byte)Math.Round(lease.CurrentOpacity * 255)) };
                canvas.SaveLayer(strength);
            }
            else
            {
                canvas.Save();
            }

            canvas.ClipRect(new SKRect(0, 0, (float)bounds.Width, (float)bounds.Height));
            canvas.Scale(1 / frame.PixelScale);
            var times = renderer.Draw(canvas, lease.GrContext, frame, new SKSize((float)bounds.Width, (float)bounds.Height));
            canvas.Restore();
            if (times is { } drawn)
            {
                owner.FrameDrawn?.Invoke(drawn, lease.GrContext);
            }
        }
    }
}

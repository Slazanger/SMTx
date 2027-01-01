using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using SkiaSharp;

namespace SMTx.App.Overlay;

/// <summary>Opens overlays as desktop windows.</summary>
public sealed class OverlayWindows(IOverlayPlatform platform) : IOverlayHost
{
    public IOverlayWindow Open(OverlayViewModel model)
    {
        var window = new OverlayWindow(model, platform);
        window.Show();
        return window;
    }
}

public sealed partial class OverlayWindow : Window, IOverlayWindow
{
    private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(400);

    private readonly OverlayViewModel? _model;
    private readonly IOverlayPlatform? _platform;
    private readonly DispatcherTimer _settled;
    private bool _byPlayer;

    public OverlayWindow(OverlayViewModel model, IOverlayPlatform platform)
        : this()
    {
        (_model, _platform, DataContext) = (model, platform, model);
        PlaceOnScreen();
        Screens.Changed += OnScreensChanged;
    }

    // For the designer.
    public OverlayWindow()
    {
        InitializeComponent();
        (MinWidth, MinHeight) = (SavedOverlay.SmallestWidth, SavedOverlay.SmallestHeight);
        _settled = new DispatcherTimer(SaveDelay, DispatcherPriority.Background, (_, _) => Remember()) { IsEnabled = false };
        Handle.PointerPressed += (_, e) => Drag(e, () => BeginMoveDrag(e));
        Grip.PointerPressed += (_, e) => Drag(e, () => BeginResizeDrag(WindowEdge.SouthEast, e));
        PositionChanged += (_, _) => OnMoved();
        SizeChanged += (_, _) => OnMoved();
        MapPlace.SizeChanged += (_, e) => _model?.Resize(e.NewSize);
        Map.PointerMoved += (_, _) => ShowHint();
        Map.PointerExited += (_, _) => ToolTip.SetTip(Map, null);
        Map.AddHandler(ContextRequestedEvent, OnContextRequested, RoutingStrategies.Tunnel);

        // The system moves the window and does not report when it has finished. A pointer move without the button pressed tells us.
        AddHandler(PointerMovedEvent, (_, e) =>
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && !_settled.IsEnabled)
            {
                _byPlayer = false;
            }
        }, RoutingStrategies.Tunnel);
    }

    event Action? IOverlayWindow.Closed
    {
        add => _gone += value;
        remove => _gone -= value;
    }

    private Action? _gone;

    /// <summary>Passes on the platform's answer. A window that the system does not know cannot let clicks through.</summary>
    public bool LetClicksThrough(bool through) => TryGetPlatformHandle() is { } handle && _platform?.LetClicksThrough(handle.Handle, through) == true;

    protected override void OnClosed(EventArgs e)
    {
        if (_settled.IsEnabled)
        {
            Remember();
        }

        Screens.Changed -= OnScreensChanged;
        base.OnClosed(e);
        _gone?.Invoke();
    }

    private void Drag(PointerPressedEventArgs e, Action begin)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _byPlayer = true;
            begin();
        }
    }

    /// <summary>
    /// The system moves windows too, for example when a screen is turned off. Only the player's own moves are remembered, so that everything returns to its place
    /// along with the screen.
    /// </summary>
    private void OnMoved()
    {
        if (_byPlayer)
        {
            _settled.Stop();
            _settled.Start();
        }
    }

    private void Remember()
    {
        _settled.Stop();
        _model?.Remember(Position, ClientSize);
    }

    private void OnScreensChanged(object? sender, EventArgs e) => PlaceOnScreen();

    private void PlaceOnScreen()
    {
        if (OverlayPlace.Fit(_model!.Saved, [.. Screens.All.Select(screen => new OverlayScreen(screen.WorkingArea, screen.Scaling, screen.IsPrimary))], _model.Others) is { } place)
        {
            _byPlayer = false;
            (Width, Height) = (place.Size.Width, place.Size.Height);
            Position = place.Position;
        }
    }

    private void ShowHint()
    {
        var hint = _model?.HintOf(Map.Navigator?.HoveredIndex ?? -1);
        if (!Equals(ToolTip.GetTip(Map), hint))
        {
            // Close it first, because the tooltip for another system belongs elsewhere.
            ToolTip.SetIsOpen(Map, false);
            ToolTip.SetTip(Map, hint);
        }
    }

    /// <summary>Opens the menu for the system under the pointer.</summary>
    private void OnContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (_model?.Navigator is { } navigator && e.TryGetPosition(Map, out var position) && navigator.SystemAt(new SKPoint((float)position.X, (float)position.Y)) is >= 0 and var system)
        {
            navigator.Select(navigator.Scene.Systems[system].Id);
            _model.Aim(navigator.Scene.Systems[system].Id);
        }
        else
        {
            e.Handled = true;
        }
    }
}

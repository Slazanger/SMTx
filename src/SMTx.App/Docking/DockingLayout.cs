using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Dock.Avalonia.Controls;
using Dock.Model.Controls;
using Dock.Model.Core;
using Dock.Model.Mvvm;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Shell;

namespace SMTx.App.Docking;

/// <summary>
/// The desktop layout: panels can be dragged, floated onto other screens and folded away. Only this folder knows the docking
/// library (decision 0003).
/// </summary>
public sealed class DockingLayout : UserControl
{
    private readonly DockControl _control = new() { InitializeFactory = false, InitializeLayout = false };
    private readonly DispatcherTimer _save;
    private Factory? _factory;
    private DockTree? _tree;
    private IRootDock? _root;
    private ShellViewModel? _shell;
    private string _arrangement = "";

    public DockingLayout()
    {
        Content = _control;
        _save = new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, (_, _) => Save()) { IsEnabled = false };
    }

    /// <summary>The IDs of the open panels.</summary>
    public IReadOnlySet<string> OpenPanels => _root is null ? new HashSet<string>() : DockTree.Panels(_root).Select(panel => panel.Panel.Id).ToHashSet();

    /// <summary>The windows with panels that were pulled out of the main one.</summary>
    public IReadOnlyList<Window> PanelWindows => [.. (_root?.Windows ?? []).Select(window => window.Host).OfType<Window>().Where(window => window.IsVisible)];

    /// <summary>What the player sees inside a dock. For the application's templates.</summary>
    public static IDataTemplate PanelTemplate { get; } =
        new FuncDataTemplate<IPanelDockable>((dockable, _) => dockable is null ? null : PanelHost.Of(dockable.Panel.Content));

    /// <summary>Remembers where everything is. Splitters say nothing when they move, so call this before closing.</summary>
    public void Save()
    {
        _save.Stop();
        if (_root is not null && _shell is not null)
        {
            var layout = DockTree.Capture(_root);
            if (ArrangementOf(layout) is var arrangement && arrangement != _arrangement)
            {
                _arrangement = arrangement;
                _shell.Workspaces.MakeOwn();
            }

            _shell.Layout = layout;
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (DataContext is ShellViewModel shell && _shell is null)
        {
            _shell = shell;
            shell.Navigation.PanelRequested += ShowPanel;
            shell.LayoutResetRequested += Reset;
            shell.LayoutSaveRequested += Save;
            shell.LayoutLoadRequested += LoadAgain;
            shell.AnotherPanelRequested += ShowAnother;
            shell.Panels.TitleChanged += Rename;
            DockTexts.Apply(Application.Current!.Resources);
            Load(shell.Layout ?? SavedLayout.Default);
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_shell is { } shell)
        {
            shell.Navigation.PanelRequested -= ShowPanel;
            shell.LayoutResetRequested -= Reset;
            shell.LayoutSaveRequested -= Save;
            shell.LayoutLoadRequested -= LoadAgain;
            shell.AnotherPanelRequested -= ShowAnother;
            shell.Panels.TitleChanged -= Rename;
            _shell = null;
            Unload();
        }
    }

    /// <summary>Which panels are open and how they lie to each other. Not their sizes, and not which one is in front: those change all the time while using them.</summary>
    private static string ArrangementOf(SavedLayout layout)
    {
        return string.Join('|', [Of(layout.Main), .. (layout.Windows ?? []).Select(window => Of(window.Area)), .. (layout.Folded ?? []).Select(fold => $"{fold.Edge}:{fold.Panel}")]);

        static string Of(SavedArea area) => $"{area.Kind}({string.Join(',', [.. area.Panels ?? [], .. (area.Areas ?? []).Select(Of)])})";
    }

    private void Load(SavedLayout layout)
    {
        _factory = new Factory { HideToolsOnClose = false, HideDocumentsOnClose = false };
        _factory.HostWindowLocator = new Dictionary<string, Func<IHostWindow?>> { [nameof(IDockWindow)] = MakeWindow };
        _factory.DefaultHostWindowLocator = MakeWindow;
        _factory.ContextLocator = new Dictionary<string, Func<object?>>();
        _factory.DockableLocator = new Dictionary<string, Func<IDockable?>>();
        _tree = new DockTree(_factory, _shell!.Panels);
        _root = _tree.Build(OnScreens(layout));
        _control.Factory = _factory;
        _control.Layout = _root;

        _factory.DockableAdded += (_, _) => SaveSoon();
        _factory.DockableRemoved += (_, _) => SaveSoon();
        _factory.DockableClosed += (_, e) =>
        {
            // "Show this system" goes to a map that is open.
            if (e.Dockable is IPanelDockable { Panel.Content: MapViewModel { IsActive: true } } && _root is not null)
            {
                DockTree.Panels(_root).Where(open => open != e.Dockable).Select(open => open.Panel.Content).OfType<MapViewModel>().FirstOrDefault()?.Activate();
            }

            SaveSoon();
        };
        _factory.DockableMoved += (_, _) => SaveSoon();
        _factory.DockableDocked += (_, _) => SaveSoon();
        _factory.DockablePinned += (_, _) => SaveSoon();
        _factory.DockableUnpinned += (_, _) => SaveSoon();
        _factory.ActiveDockableChanged += (_, _) => SaveSoon();
        _factory.WindowMoveDragEnd += (_, _) => SaveSoon();
        _factory.WindowOpened += (_, e) =>
        {
            if (e.Window is { } window)
            {
                NameWindow(window);
            }
        };
        _factory.WindowClosed += (_, _) => SaveSoon();
        _factory.FocusedDockableChanged += (_, e) =>
        {
            if (e.Dockable is IPanelDockable { Panel.Content: MapViewModel map })
            {
                map.Activate();
            }
        };
        _tree.AddWindows(_root);

        _arrangement = ArrangementOf(DockTree.Capture(_root));

        // "Show this system" goes to a map that is open.
        var maps = DockTree.Panels(_root).Select(open => open.Panel.Content).OfType<MapViewModel>().ToList();
        if (!maps.Any(map => map.IsActive))
        {
            maps.FirstOrDefault()?.Activate();
        }

        if (_root.Windows is { Count: > 0 })
        {
            // Each window that opens takes the keyboard.
            (TopLevel.GetTopLevel(this) as Window)?.Activate();
        }
    }

    /// <summary>Moves windows back that were on a screen which is no longer there.</summary>
    private SavedLayout OnScreens(SavedLayout layout)
    {
        if (TopLevel.GetTopLevel(this)?.Screens is not { } screens || layout.Windows is null)
        {
            return layout;
        }

        var areas = screens.All.OrderByDescending(screen => screen.IsPrimary).Select(screen => screen.WorkingArea).ToArray();
        return layout with { Windows = [.. layout.Windows.Select(window => Reachable(window, areas))] };
    }

    /// <summary>A window can be reached if enough of its title bar is on a screen to drag it.</summary>
    internal static SavedPanelWindow Reachable(SavedPanelWindow window, IReadOnlyList<PixelRect> screens)
    {
        if (screens.Count == 0 || (double.IsFinite(window.X) && double.IsFinite(window.Y) && screens.Any(OnIt)))
        {
            return window;
        }

        return window with { X = screens[0].X + 60, Y = screens[0].Y + 60 };

        bool OnIt(PixelRect screen) =>
            Math.Min(window.X + window.Width, screen.Right) - Math.Max(window.X, screen.X) >= 100 && window.Y >= screen.Y - 10 && window.Y <= screen.Bottom - 40;
    }

    private void Unload()
    {
        _save.Stop();
        _root?.ExitWindows.Execute(null);
        _control.Layout = null;
        (_root, _tree, _factory) = (null, null, null);
    }

    private void Reset() => Replace(_shell!.UsualLayout);

    private void LoadAgain() => Replace(_shell!.Layout);

    private void Replace(SavedLayout? layout)
    {
        Unload();
        Load(layout ?? SavedLayout.Default);
        SaveSoon();
    }

    private void SaveSoon()
    {
        _save.Stop();
        _save.Start();
    }

    private void Rename(Panels.Panel panel)
    {
        if (_root is null || DockTree.Panels(_root).FirstOrDefault(open => open.Panel == panel) is not { } dockable)
        {
            return;
        }

        dockable.Title = panel.Title;
        foreach (var window in _root.Windows ?? [])
        {
            NameWindow(window);
        }
    }

    private static void NameWindow(IDockWindow window)
    {
        if (window.Layout is { } inside)
        {
            window.Host?.SetTitle($"{string.Join(", ", DockTree.Panels(inside).Select(panel => panel.Panel.Title))} - {Strings.AppName}");
        }
    }

    private void ShowAnother(string kind) => ShowPanel(PanelSet.NextId(kind, OpenPanels));

    private void ShowPanel(string id)
    {
        if (_root is null || _factory is null || _tree is null)
        {
            return;
        }

        var dockable = DockTree.Panels(_root).FirstOrDefault(panel => panel.Panel.Id == id);
        if (dockable is not null && _factory.IsDockablePinned(dockable, _factory.FindRoot(dockable) ?? _root))
        {
            _factory.PreviewPinnedDockable(dockable);
            return;
        }

        dockable ??= _tree.Open(_root, id);
        if (dockable is { Owner: IDock owner })
        {
            _factory.SetActiveDockable(dockable);
            _factory.SetFocusedDockable(owner, dockable);
            _factory.ActivateWindow(dockable);
        }
    }

    private HostWindow MakeWindow()
    {
        var window = new HostWindow();

        // Shortcuts work in every window of the app.
        window.AddHandler(KeyDownEvent, (_, e) => (TopLevel.GetTopLevel(this) as MainWindow)?.HandleShortcut(e), RoutingStrategies.Tunnel);
        return window;
    }
}

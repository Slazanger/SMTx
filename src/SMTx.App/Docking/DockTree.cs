using Dock.Model.Controls;
using Dock.Model.Core;
using Dock.Model.Mvvm;
using SMTx.App.Panels;

namespace SMTx.App.Docking;

/// <summary>Turns a saved layout into docks and back.</summary>
internal sealed class DockTree(Factory factory, PanelSet panels)
{
    private readonly List<IDockWindow> _windows = [];

    /// <summary>The layout of a new installation.</summary>
    public static SavedLayout Default { get; } = new(new SavedArea(AreaKind.Row, Areas:
    [
        new SavedArea(AreaKind.Tabs, 0.77, Panels: ["map", "regions"], Front: "map", IsMain: true),
        new SavedArea(AreaKind.Column, 0.23, Areas:
        [
            new SavedArea(AreaKind.Tabs, 0.5, Panels: ["details", "characters"], Front: "details"),
            new SavedArea(AreaKind.Tabs, 0.5, Panels: ["intel", "kills", "game-log"], Front: "intel"),
        ]),
    ]));

    /// <summary>Makes everything in the main window. Follow it with <see cref="AddWindows"/>.</summary>
    public IRootDock Build(SavedLayout layout)
    {
        // A panel can only be in one place, whatever the file says.
        var used = new HashSet<string>();
        var main = Area(layout.Main, used, isMain: true) ?? Tabs([], null, 1, isMain: true);
        if (!Contains(main, dock => dock is IDocumentDock))
        {
            main = Beside(main, Tabs([], null, 0.7, isMain: true), WindowEdge.Left);
        }

        var folded = new List<IDockable>();
        foreach (var fold in layout.Folded ?? [])
        {
            if (Make([fold.Panel], used) is [var dockable])
            {
                var dock = Tabs([dockable], null, 0.23, isMain: false);
                ((IToolDock)dock).Alignment = Enum.Parse<Alignment>(fold.Edge.ToString());
                main = Beside(main, dock, fold.Edge);
                folded.Add(dockable);
            }
        }

        var root = Root(main);
        root.Windows = factory.CreateList<IDockWindow>();
        foreach (var saved in layout.Windows ?? [])
        {
            if (Area(saved.Area, used, isMain: false) is { } area)
            {
                _windows.Add(Window(area, saved));
            }
        }

        factory.InitLayout(root);
        foreach (var dockable in folded)
        {
            factory.PinDockable(dockable);
        }

        return root;
    }

    /// <summary>Opens the other windows. Only once the main one is ready: they belong to it, and it wants to know when they open.</summary>
    public void AddWindows(IRootDock root)
    {
        foreach (var window in _windows)
        {
            factory.AddWindow(root, window);
        }

        root.ShowWindows.Execute(null);
    }

    public static SavedLayout Capture(IRootDock root)
    {
        var folded = new List<SavedFold>();
        foreach (var place in Roots(root))
        {
            // Folded in another window, it comes back in the main one.
            AddFolds(place.LeftPinnedDockables, WindowEdge.Left);
            AddFolds(place.RightPinnedDockables, WindowEdge.Right);
            AddFolds(place.TopPinnedDockables, WindowEdge.Top);
            AddFolds(place.BottomPinnedDockables, WindowEdge.Bottom);
        }

        var windows = new List<SavedPanelWindow>();
        foreach (var window in root.Windows ?? [])
        {
            window.Save();
            if (window.Layout is { } layout && Capture(layout, 1) is { } area)
            {
                windows.Add(new SavedPanelWindow(window.X, window.Y, window.Width, window.Height, area));
            }
        }

        return new SavedLayout(Capture(root, 1) ?? Default.Main, windows, folded);

        void AddFolds(IList<IDockable>? dockables, WindowEdge edge) =>
            folded.AddRange((dockables ?? []).OfType<IPanelDockable>().Select(dockable => new SavedFold(dockable.Panel.Id, edge)));
    }

    /// <summary>Every panel that is open, wherever it is.</summary>
    public static IEnumerable<IPanelDockable> Panels(IRootDock root) => Roots(root).SelectMany(place => (IEnumerable<IDockable>)
        [
            place, .. place.LeftPinnedDockables ?? [], .. place.RightPinnedDockables ?? [], .. place.TopPinnedDockables ?? [], .. place.BottomPinnedDockables ?? [],
        ]).SelectMany(All).OfType<IPanelDockable>();

    /// <summary>The main window and the others.</summary>
    private static IEnumerable<IRootDock> Roots(IRootDock root) => [root, .. (root.Windows ?? []).Select(window => window.Layout).OfType<IRootDock>()];

    /// <summary>Opens a panel where panels of its kind go.</summary>
    public IPanelDockable? Open(IRootDock root, string id)
    {
        if (Make([id], []) is not [IPanelDockable dockable])
        {
            return null;
        }

        var home = dockable.Panel.Info.IsMain
            ? All(root).OfType<IDocumentDock>().FirstOrDefault()
            : (IDock?)All(root).OfType<IToolDock>().FirstOrDefault(dock => dock.VisibleDockables is { Count: > 0 });
        if (home is not null)
        {
            factory.AddDockable(home, dockable);
            return dockable;
        }

        // Nowhere to put it, so make a place at the right.
        var place = Tabs([dockable], dockable, dockable.Panel.Info.IsMain ? 0.7 : 0.23, dockable.Panel.Info.IsMain);
        if (root.VisibleDockables is [IDock main, ..])
        {
            factory.SplitToDock(main, place, DockOperation.Right);
        }

        return dockable;
    }

    private static IEnumerable<IDockable> All(IDockable dockable) =>
        dockable is IDock { VisibleDockables: { } inside } ? inside.SelectMany(All).Prepend(dockable) : [dockable];

    private static bool Contains(IDockable dockable, Func<IDockable, bool> condition) => All(dockable).Any(condition);

    private static SavedArea? Capture(IDockable dockable, double share)
    {
        switch (dockable)
        {
            case IRootDock root:
                return root.VisibleDockables is [var main, ..] ? Capture(main, share) : null;

            case IProportionalDock proportional:
                var inside = (proportional.VisibleDockables ?? []).Where(child => child is not IProportionalDockSplitter).ToList();
                var areas = inside.Select(child => Capture(child, Share(child, inside.Count))).OfType<SavedArea>().ToList();
                return areas.Count switch
                {
                    0 => null,
                    1 => areas[0] with { Share = share },
                    _ => new SavedArea(proportional.Orientation == Orientation.Horizontal ? AreaKind.Row : AreaKind.Column, share, areas),
                };

            case IDock tabs:
                string[] ids = [.. (tabs.VisibleDockables ?? []).OfType<IPanelDockable>().Select(panel => panel.Panel.Id)];
                return ids.Length == 0 && tabs is not IDocumentDock
                    ? null
                    : new SavedArea(AreaKind.Tabs, share, Panels: ids, Front: (tabs.ActiveDockable as IPanelDockable)?.Panel.Id, IsMain: tabs is IDocumentDock);

            default:
                return null;
        }
    }

    private static double Share(IDockable dockable, int siblings) =>
        double.IsFinite(dockable.Proportion) && dockable.Proportion > 0 ? Math.Round(dockable.Proportion, 4) : Math.Round(1.0 / siblings, 4);

    private IDock? Area(SavedArea area, HashSet<string> used, bool isMain)
    {
        double share = double.IsFinite(area.Share) ? Math.Clamp(area.Share, 0.05, 1) : 1;
        if (area.Kind == AreaKind.Tabs)
        {
            var dockables = Make(area.Panels ?? [], used);
            return dockables.Count == 0 && !(isMain && area.IsMain)
                ? null
                : Tabs(dockables, dockables.FirstOrDefault(dockable => dockable.Id == area.Front), share, area.IsMain);
        }

        var inside = (area.Areas ?? []).Select(child => Area(child, used, isMain)).OfType<IDock>().ToList();
        if (inside.Count <= 1)
        {
            return inside.FirstOrDefault();
        }

        return Split(inside, area.Kind == AreaKind.Row ? Orientation.Horizontal : Orientation.Vertical, share);
    }

    private IDock Split(IReadOnlyList<IDock> inside, Orientation orientation, double share)
    {
        var dock = factory.CreateProportionalDock();
        dock.Orientation = orientation;
        dock.Proportion = share;
        dock.VisibleDockables = factory.CreateList<IDockable>();
        foreach (var child in inside)
        {
            if (dock.VisibleDockables.Count > 0)
            {
                dock.VisibleDockables.Add(factory.CreateProportionalDockSplitter());
            }

            dock.VisibleDockables.Add(child);
        }

        dock.ActiveDockable = inside[0];

        // Tools fold to the edge that they are nearest to.
        int middle = inside.ToList().FindIndex(child => Contains(child, inner => inner is IDocumentDock));
        for (int i = 0; middle >= 0 && i < inside.Count; i++)
        {
            foreach (var tools in i == middle ? [] : All(inside[i]).OfType<IToolDock>())
            {
                tools.Alignment = (orientation == Orientation.Horizontal, i < middle) switch
                {
                    (true, true) => Alignment.Left,
                    (true, false) => Alignment.Right,
                    (false, true) => Alignment.Top,
                    _ => Alignment.Bottom,
                };
            }
        }

        return dock;
    }

    private IDock Beside(IDock main, IDock other, WindowEdge edge)
    {
        main.Proportion = 1 - other.Proportion;
        return Split(
            edge is WindowEdge.Left or WindowEdge.Top ? [other, main] : [main, other],
            edge is WindowEdge.Left or WindowEdge.Right ? Orientation.Horizontal : Orientation.Vertical,
            1);
    }

    private IDock Tabs(IReadOnlyList<IDockable> dockables, IDockable? front, double share, bool isMain)
    {
        IDock dock;
        if (isMain)
        {
            var documents = factory.CreateDocumentDock();
            documents.CanCreateDocument = false;

            // The place for maps stays when the last one is closed.
            documents.IsCollapsable = false;
            dock = documents;
        }
        else
        {
            var tools = factory.CreateToolDock();
            tools.Alignment = Alignment.Right;
            tools.GripMode = GripMode.Visible;
            dock = tools;
        }

        dock.Proportion = share;
        dock.VisibleDockables = factory.CreateList([.. dockables]);
        dock.ActiveDockable = front ?? dockables.FirstOrDefault();
        return dock;
    }

    private IRootDock Root(IDock main)
    {
        var root = factory.CreateRootDock();
        root.VisibleDockables = factory.CreateList<IDockable>(main);
        root.ActiveDockable = root.DefaultDockable = main;
        root.IsCollapsable = false;
        return root;
    }

    private IDockWindow Window(IDock area, SavedPanelWindow saved)
    {
        var window = factory.CreateDockWindow();
        (window.X, window.Y, window.Width, window.Height) = (saved.X, saved.Y, Math.Max(saved.Width, 200), Math.Max(saved.Height, 150));
        window.Title = "";
        window.Layout = Root(area);
        return window;
    }

    private List<IDockable> Make(IEnumerable<string> ids, HashSet<string> used)
    {
        var made = new List<IDockable>();
        foreach (string id in ids)
        {
            // Skips panels of another version or device.
            if (used.Add(id) && panels.Find(id) is { } panel)
            {
                made.Add(panel.Info.IsMain ? new PanelDocument(panel) : new PanelTool(panel));
            }
        }

        return made;
    }
}

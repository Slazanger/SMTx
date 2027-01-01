using System.Text.Json.Serialization;

namespace SMTx.App.Panels;

public enum AreaKind
{
    /// <summary>Areas side by side.</summary>
    Row,

    /// <summary>Areas above each other.</summary>
    Column,

    /// <summary>One or more panels, one in front of the others.</summary>
    Tabs,
}

/// <summary>Part of a window. A row or column has <see cref="Areas"/>; tabs have <see cref="Panels"/>.</summary>
/// <param name="Share">How much of the row or column it takes, from 0 to 1.</param>
/// <param name="IsMain">Where maps go.</param>
/// <param name="Front">The ID of the panel in front.</param>
public sealed record SavedArea(
    AreaKind Kind,
    double Share = 1,
    IReadOnlyList<SavedArea>? Areas = null,
    IReadOnlyList<string>? Panels = null,
    string? Front = null,
    bool IsMain = false);

/// <summary>A window of its own, in screen coordinates.</summary>
public sealed record SavedPanelWindow(double X, double Y, double Width, double Height, SavedArea Area);

public enum WindowEdge
{
    Left,
    Right,
    Top,
    Bottom,
}

/// <summary>A panel folded away at the edge of the main window.</summary>
public sealed record SavedFold(string Panel, WindowEdge Edge);

/// <summary>Where every panel is, in the app's own terms: nothing in it depends on the docking library.</summary>
public sealed record SavedLayout(SavedArea Main, IReadOnlyList<SavedPanelWindow>? Windows = null, IReadOnlyList<SavedFold>? Folded = null)
{
    /// <summary>The layout of a new installation.</summary>
    public static SavedLayout Default { get; } = new(new SavedArea(AreaKind.Row, Areas:
    [
        new SavedArea(AreaKind.Tabs, 0.77, Panels: ["map", "regions"], Front: "map", IsMain: true),
        new SavedArea(AreaKind.Column, 0.23, Areas:
        [
            new SavedArea(AreaKind.Tabs, 0.5, Panels: ["details"], Front: "details"),
            new SavedArea(AreaKind.Tabs, 0.5, Panels: ["intel", "kills", "camps", "game-log"], Front: "intel"),
        ]),
    ]));

    /// <summary>The IDs of all open panels, also those in other windows and those folded away.</summary>
    [JsonIgnore]
    public IEnumerable<string> Panels => [.. PanelsOf(Main), .. (Windows ?? []).SelectMany(window => PanelsOf(window.Area)), .. (Folded ?? []).Select(fold => fold.Panel)];

    /// <summary>Which panels are open and how they lie to each other. Not their sizes, and not which one is in front: those change all the time while using them.</summary>
    [JsonIgnore]
    public string Arrangement
    {
        get
        {
            return string.Join('|', [Of(Main), .. (Windows ?? []).Select(window => Of(window.Area)), .. (Folded ?? []).Select(fold => $"{fold.Edge}:{fold.Panel}")]);

            static string Of(SavedArea area) => $"{area.Kind}({string.Join(',', [.. area.Panels ?? [], .. (area.Areas ?? []).Select(Of)])})";
        }
    }

    /// <summary>With one more panel, where panels of its kind go.</summary>
    /// <param name="isMain">It goes beside the maps.</param>
    /// <param name="inFront">Before the others in the same place.</param>
    public SavedLayout With(string panel, bool isMain, bool inFront = false)
    {
        if (Panels.Contains(panel))
        {
            return this;
        }

        bool isPlaced = false;
        var main = Add(Main);
        return this with
        {
            Main = isPlaced ? main : new SavedArea(AreaKind.Row, Areas: isMain
                ? [new(AreaKind.Tabs, 0.7, Panels: [panel], Front: panel, IsMain: true), Main with { Share = 0.3 }]
                : [Main with { Share = 0.77 }, new(AreaKind.Tabs, 0.23, Panels: [panel], Front: panel)]),
        };

        SavedArea Add(SavedArea area)
        {
            if (isPlaced)
            {
                return area;
            }

            if (area.Kind != AreaKind.Tabs)
            {
                return area with { Areas = [.. (area.Areas ?? []).Select(Add)] };
            }

            if (area.IsMain != isMain)
            {
                return area;
            }

            isPlaced = true;
            return area with { Panels = [.. area.Panels ?? [], panel], Front = inFront ? panel : area.Front ?? panel };
        }
    }

    /// <summary>Without a panel. The others take its room.</summary>
    public SavedLayout Without(string panel) => this with
    {
        // The place for maps stays, also when it is empty.
        Main = DropEmpty(Remove(Main, panel) ?? new SavedArea(AreaKind.Tabs, Panels: [], IsMain: true)),
        Windows = Windows is null ? null : [.. Windows.Select(window => (window, Area: Remove(window.Area, panel))).Where(left => left.Area is not null).Select(left => left.window with { Area = left.Area! })],
        Folded = Folded is null ? null : [.. Folded.Where(fold => fold.Panel != panel)],
    };

    /// <summary>The groups of tabs in the main window, in the order that <see cref="MoveTo"/> counts them.</summary>
    [JsonIgnore]
    public IReadOnlyList<SavedArea> Groups => [.. GroupsOf(Main)];

    /// <summary>With an open panel as a tab of a group in the main window.</summary>
    /// <param name="group">Its index in <see cref="Groups"/>.</param>
    /// <param name="at">Before which of the tabs that are there now. Null for the end, if it is from another group.</param>
    public SavedLayout MoveTo(string panel, int group, int? at = null)
    {
        int index = -1;
        return Moving(panel, Change(Main, area =>
        {
            if (++index != group || (at is null && Has(area, panel)))
            {
                return area;
            }

            var tabs = (area.Panels ?? []).ToList();
            tabs.Insert(Math.Clamp(at ?? tabs.Count, 0, tabs.Count), Moved);
            return area with { Panels = tabs, Front = area.Front is null || area.Front == panel ? Moved : area.Front };
        })!);
    }

    /// <summary>With an open panel in a new group beside a part of the main window, which makes room for it.</summary>
    /// <param name="path">Which of the areas to go into, from the outermost one. Empty for the whole window.</param>
    /// <param name="isMain">It is for the place where maps go.</param>
    /// <param name="share">How much of that part it takes.</param>
    public SavedLayout MoveBeside(string panel, IReadOnlyList<int> path, WindowEdge edge, bool isMain, double share = 0.5)
    {
        return Moving(panel, At(Main, 0));

        SavedArea At(SavedArea area, int depth)
        {
            if (depth < path.Count)
            {
                return area with { Areas = [.. (area.Areas ?? []).Select((child, i) => i == path[depth] ? At(child, depth + 1) : child)] };
            }

            var old = area with { Share = 1 - share };
            var added = new SavedArea(AreaKind.Tabs, share, Panels: [Moved], Front: Moved, IsMain: isMain);
            return new SavedArea(edge is WindowEdge.Left or WindowEdge.Right ? AreaKind.Row : AreaKind.Column, area.Share, edge is WindowEdge.Left or WindowEdge.Top ? [added, old] : [old, added]);
        }
    }

    /// <summary>With a panel in a new group, beside the one it was a tab of. Both are of the same size. A panel without others in its group stays.</summary>
    /// <param name="isMain">It is for the place where maps go.</param>
    public SavedLayout SplitOff(string panel, WindowEdge edge, bool isMain) => Moving(panel, Change(Main, area =>
    {
        if (!Has(area, panel) || area.Panels!.Count < 2)
        {
            return area;
        }

        var old = area with { Share = 0.5 };
        var split = new SavedArea(AreaKind.Tabs, 0.5, Panels: [Moved], Front: Moved, IsMain: isMain);
        return new SavedArea(edge is WindowEdge.Left or WindowEdge.Right ? AreaKind.Row : AreaKind.Column, area.Share, edge is WindowEdge.Left or WindowEdge.Top ? [split, old] : [old, split]);
    })!);

    /// <summary>With a tab further to the front or back of its group.</summary>
    public SavedLayout Shift(string panel, int by) => this with
    {
        Main = Change(Main, area =>
        {
            var tabs = (area.Panels ?? []).ToList();
            int from = tabs.IndexOf(panel);
            if (from < 0 || from + by < 0 || from + by >= tabs.Count)
            {
                return area;
            }

            tabs.RemoveAt(from);
            tabs.Insert(from + by, panel);
            return area with { Panels = tabs };
        })!,
    };

    /// <summary>With a panel before the others of its group.</summary>
    public SavedLayout InFront(string panel) => this with { Main = Change(Main, area => Has(area, panel) ? area with { Front = panel } : area)! };

    /// <summary>With other sizes in one row or column.</summary>
    /// <param name="path">Which of the areas to go into, from the outermost one.</param>
    /// <param name="sizes">Of each area in it, in any unit.</param>
    public SavedLayout Resize(IReadOnlyList<int> path, IReadOnlyList<double> sizes)
    {
        return this with { Main = At(Main, 0) };

        SavedArea At(SavedArea area, int depth)
        {
            var inside = area.Areas ?? [];
            if (depth < path.Count)
            {
                return area with { Areas = [.. inside.Select((child, i) => i == path[depth] ? At(child, depth + 1) : child)] };
            }

            // Nothing gets so small that it cannot be found again.
            double sum = sizes.Sum();
            double[] shares = sum > 0 ? [.. sizes.Select(size => Math.Max(size / sum, 0.05))] : [];
            return shares.Length != inside.Count ? area : area with { Areas = [.. inside.Select((child, i) => child with { Share = Math.Round(shares[i] / shares.Sum(), 4) })] };
        }
    }

    /// <summary>What a panel is called while it is in its old place and in the new one.</summary>
    private const string Moved = "\0";

    /// <param name="main">The main window with <see cref="Moved"/> where the panel goes.</param>
    private SavedLayout Moving(string panel, SavedArea main)
    {
        var placed = this with { Main = main };
        if (!Panels.Contains(panel) || !placed.Panels.Contains(Moved))
        {
            return this;
        }

        var left = placed.Without(panel);
        var moved = left with
        {
            Main = Change(left.Main, area => area with { Panels = [.. (area.Panels ?? []).Select(id => id == Moved ? panel : id)], Front = area.Front == Moved ? panel : area.Front })!,
        };
        return moved.Arrangement == Arrangement ? this : moved;
    }

    private static bool Has(SavedArea area, string panel) => area.Panels?.Contains(panel) == true;

    private static IEnumerable<SavedArea> GroupsOf(SavedArea area) => area.Kind == AreaKind.Tabs ? [area] : (area.Areas ?? []).SelectMany(GroupsOf);

    /// <summary>Only one place for maps stays when it is empty, and only if there is no other.</summary>
    private static SavedArea DropEmpty(SavedArea main) =>
        GroupsOf(main).Any(area => area.IsMain && area.Panels is { Count: > 0 }) ? Change(main, area => area.Panels is { Count: > 0 } ? area : null) ?? main : main;

    private static IEnumerable<string> PanelsOf(SavedArea area) => [.. area.Panels ?? [], .. (area.Areas ?? []).SelectMany(PanelsOf)];

    private static SavedArea? Remove(SavedArea area, string panel) => Change(area, tabs =>
    {
        string[] left = [.. (tabs.Panels ?? []).Where(id => id != panel)];
        return left.Length == 0 && !tabs.IsMain ? null : tabs with { Panels = left, Front = tabs.Front == panel ? left.FirstOrDefault() : tabs.Front };
    });

    /// <summary>Changes each group of tabs, or leaves it out. Rows in rows and columns in columns become one.</summary>
    private static SavedArea? Change(SavedArea area, Func<SavedArea, SavedArea?> change)
    {
        if (area.Kind == AreaKind.Tabs)
        {
            return change(area);
        }

        var before = area.Areas ?? [];
        SavedArea[] areas = [.. before.Select(inside => Change(inside, change)).OfType<SavedArea>()];
        double sum = areas.Sum(inside => inside.Share);
        return areas switch
        {
            [] => null,
            [var only] => only with { Share = area.Share },
            _ when areas.Length < before.Count && sum > 0 => area with { Areas = [.. areas.Select(inside => inside with { Share = Math.Round(inside.Share / sum, 4) }).SelectMany(Opened)] },
            _ => area with { Areas = [.. areas.SelectMany(Opened)] },
        };

        IEnumerable<SavedArea> Opened(SavedArea inside) => inside.Kind != area.Kind || inside.Areas is not { } parts ? [inside]
            : parts.Select(part => part with { Share = Math.Round(part.Share * inside.Share / parts.Sum(other => other.Share), 4) });
    }
}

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
        Main = Remove(Main, panel) ?? new SavedArea(AreaKind.Tabs, Panels: [], IsMain: true),
        Windows = Windows is null ? null : [.. Windows.Select(window => (window, Area: Remove(window.Area, panel))).Where(left => left.Area is not null).Select(left => left.window with { Area = left.Area! })],
        Folded = Folded is null ? null : [.. Folded.Where(fold => fold.Panel != panel)],
    };

    private static IEnumerable<string> PanelsOf(SavedArea area) => [.. area.Panels ?? [], .. (area.Areas ?? []).SelectMany(PanelsOf)];

    private static SavedArea? Remove(SavedArea area, string panel)
    {
        if (area.Kind == AreaKind.Tabs)
        {
            string[] left = [.. (area.Panels ?? []).Where(id => id != panel)];
            return left.Length == 0 && !area.IsMain ? null : area with { Panels = left, Front = area.Front == panel ? left.FirstOrDefault() : area.Front };
        }

        var before = area.Areas ?? [];
        SavedArea[] areas = [.. before.Select(inside => Remove(inside, panel)).OfType<SavedArea>()];
        double sum = areas.Sum(inside => inside.Share);
        return areas switch
        {
            [] => null,
            [var only] => only with { Share = area.Share },
            _ when areas.Length < before.Count && sum > 0 => area with { Areas = [.. areas.Select(inside => inside with { Share = Math.Round(inside.Share / sum, 4) })] },
            _ => area with { Areas = areas },
        };
    }
}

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
public sealed record SavedLayout(SavedArea Main, IReadOnlyList<SavedPanelWindow>? Windows = null, IReadOnlyList<SavedFold>? Folded = null);

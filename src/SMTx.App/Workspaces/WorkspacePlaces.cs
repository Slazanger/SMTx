using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Panels;

namespace SMTx.App.Workspaces;

/// <summary>A panel in the picture of a layout.</summary>
public sealed record PlacedPanel(string Id, string Name, string Icon);

/// <summary>Where a workspace's panels are, and how to move them without using the screen itself. <see cref="LayoutPicture"/> draws the picture.</summary>
/// <param name="get">The current layout.</param>
/// <param name="edit">Saves a change to the layout.</param>
/// <param name="about">What a map opens with, to tell several maps apart. Null for everything else.</param>
public sealed partial class WorkspacePlaces(Func<SavedLayout> get, Action<Func<SavedLayout, SavedLayout>> edit, PanelSet panels, Func<string, string?> about) : ObservableObject
{
    private string? _chosen;

    /// <summary>The layout or the selected panel may have changed.</summary>
    public event Action? Changed;

    public SavedLayout Layout => get();

    /// <summary>Stays the same for as long as the picture does.</summary>
    public string Shape
    {
        get
        {
            var layout = Layout;
            return string.Join('|', [layout.Arrangement, .. Of(layout.Main), .. layout.Panels.Select(about).OfType<string>()]);

            static IEnumerable<string> Of(SavedArea area) =>
                [area.Share.ToString(CultureInfo.InvariantCulture), area.Front ?? "", area.IsMain ? "main" : "", .. (area.Areas ?? []).SelectMany(Of)];
        }
    }

    /// <summary>The ID of the panel to move. Null if none is selected, or if it is no longer open.</summary>
    public string? Chosen => _chosen is { } id && Layout.Panels.Contains(id) ? id : null;

    public bool HasChosen => Chosen is not null;

    public string? ChosenName => Chosen is { } id ? Describe(id)?.Name : null;

    /// <summary>Panels that are open, but not in the main window.</summary>
    public IReadOnlyList<PlacedPanel> Away => PanelsIn(Layout.Panels.Except(Layout.Groups.SelectMany(group => group.Panels ?? [])));

    private IReadOnlyList<string> Tabs => Chosen is { } id ? Layout.Groups.FirstOrDefault(group => group.Panels?.Contains(id) == true)?.Panels ?? [] : [];

    private bool IsMain => Chosen is { } id && IsMainPanel(id);

    /// <summary>The panel belongs in the main area, where maps go.</summary>
    public bool IsMainPanel(string id) => panels.Describe(id)?.Info.IsMain == true;

    /// <summary>The panels from the list that this device has.</summary>
    public IReadOnlyList<PlacedPanel> PanelsIn(IEnumerable<string> ids) => [.. ids.Select(Describe).OfType<PlacedPanel>()];

    /// <summary>Selects a panel, or clears the selection if it was already selected.</summary>
    public void Choose(string id)
    {
        _chosen = id == Chosen ? null : id;
        Refresh();
    }

    /// <summary>The selected panel can become a tab in this group. Maps can only go where other maps are.</summary>
    public bool CanMoveTo(SavedArea group) => Chosen is { } id && group.Panels?.Contains(id) != true && (group.IsMain || !IsMain);

    /// <param name="group">The group's index in <see cref="SavedLayout.Groups"/>.</param>
    public void MoveTo(int group) => Edit((layout, id) => layout.MoveTo(id, group));

    /// <summary>Puts a panel where the player dragged it, whichever panel is selected.</summary>
    public void Drop(Func<SavedLayout, SavedLayout> change) => edit(change);

    /// <summary>Resizes the areas of a row or column.</summary>
    public void Resize(IReadOnlyList<int> path, IReadOnlyList<double> sizes) => edit(layout => layout.Resize(path, sizes));

    public void Refresh()
    {
        OnPropertyChanged(nameof(HasChosen));
        OnPropertyChanged(nameof(ChosenName));
        foreach (var command in new IRelayCommand[] { SplitOffCommand, InFrontCommand, EarlierCommand, LaterCommand })
        {
            command.NotifyCanExecuteChanged();
        }

        Changed?.Invoke();
    }

    [RelayCommand(CanExecute = nameof(CanSplitOff))]
    private void SplitOff(WindowEdge edge)
    {
        bool isMain = IsMain;
        Edit((layout, id) => layout.SplitOff(id, edge, isMain));
    }

    private bool CanSplitOff() => Tabs.Count > 1;

    [RelayCommand(CanExecute = nameof(CanBeInFront))]
    private void InFront() => Edit((layout, id) => layout.InFront(id));

    private bool CanBeInFront() => Chosen is { } id && Layout.Groups.Any(group => group.Panels?.Contains(id) == true && group.Front != id);

    [RelayCommand(CanExecute = nameof(CanGoEarlier))]
    private void Earlier() => Edit((layout, id) => layout.Shift(id, -1));

    private bool CanGoEarlier() => Tabs.Count > 1 && Tabs[0] != Chosen;

    [RelayCommand(CanExecute = nameof(CanGoLater))]
    private void Later() => Edit((layout, id) => layout.Shift(id, 1));

    private bool CanGoLater() => Tabs.Count > 1 && Tabs[^1] != Chosen;

    private void Edit(Func<SavedLayout, string, SavedLayout> change)
    {
        if (Chosen is { } id)
        {
            edit(layout => change(layout, id));
        }
    }

    private PlacedPanel? Describe(string id) => panels.Describe(id) is var (info, name) ? new(id, about(id) is { } what ? $"{name}: {what}" : name, info.Icon) : null;
}

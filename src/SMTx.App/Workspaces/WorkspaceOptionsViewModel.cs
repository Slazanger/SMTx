using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Alerts;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.World;
using SMTx.Map;

namespace SMTx.App.Workspaces;

/// <summary>A panel or layer that a workspace may or may not include.</summary>
public sealed class WorkspacePart(string name, Func<bool> get, Action<bool> set, string id = "") : ObservableObject
{
    /// <summary>The ID of a panel. Empty for a layer.</summary>
    public string Id => id;

    public string Name => name;

    public bool IsOn
    {
        get => get();
        set
        {
            if (value != IsOn)
            {
                set(value);
            }
        }
    }

    public void Refresh() => OnPropertyChanged(nameof(IsOn));
}

/// <summary>What one map of a workspace shows.</summary>
/// <param name="get">The map's look, given what it opens with: a warzone has values and a background of its own.</param>
public sealed class WorkspaceMap(
    string id, string name, IReadOnlyList<Choice<MapPart?>> starts, Func<MapPart?> getStart, Action<MapPart?> setStart, Func<MapLook> get, Action<MapLook> set, Action close) : ObservableObject
{
    public string Id => id;

    public string Name => name;

    public string CloseLabel => $"{Strings.DockClose}: {name}";

    public IRelayCommand CloseCommand { get; } = new RelayCommand(close);

    public string StartLabel => $"{name}: {Strings.MapStart}";

    public IReadOnlyList<Choice<MapPart?>> StartChoices => starts;

    /// <summary>What the map opens with.</summary>
    public Choice<MapPart?> Start
    {
        get => starts.FirstOrDefault(choice => choice.Value == getStart()) ?? starts[0];
        set
        {
            if (value is not null && value.Value != getStart())
            {
                setStart(value.Value);
            }
        }
    }

    public string ValueLabel => $"{name}: {Strings.ValueName}";

    public string BackgroundLabel => $"{name}: {Strings.BackgroundName}";

    public IReadOnlyList<Choice<ValueKind>> ValueChoices { get; } = ValueCalculator.Kinds;

    public IReadOnlyList<Choice<BackgroundKind>> BackgroundChoices { get; } = ValueCalculator.Backgrounds;

    // A drop-down sets null while its items change. That is not a choice by the player.
    public Choice<ValueKind> Value
    {
        get => ValueChoices.FirstOrDefault(choice => choice.Value == get().Value) ?? ValueChoices[0];
        set
        {
            if (value is not null && value.Value != get().Value)
            {
                set(get() with { Value = value.Value });
            }
        }
    }

    public Choice<BackgroundKind> Background
    {
        get => BackgroundChoices.FirstOrDefault(choice => choice.Value == get().Background) ?? BackgroundChoices[0];
        set
        {
            if (value is not null && value.Value != get().Background)
            {
                set(get() with { Background = value.Value });
            }
        }
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(Start));
        OnPropertyChanged(nameof(Value));
        OnPropertyChanged(nameof(Background));
    }
}

/// <summary>The contents of each workspace, and the workspaces that the player adds.</summary>
public sealed partial class WorkspaceOptionsViewModel : PanelViewModel
{
    public const string PanelId = "workspaces";

    private readonly WorkspaceViewModel _workspaces;
    private readonly PanelSet _panels;
    private readonly IReadOnlyList<Choice<MapPart?>> _starts;
    private string _selected;
    private (WorkspaceChoice Selected, WorkspaceChoice[] Choices)? _told;
    private bool _isNotifying;

    public WorkspaceOptionsViewModel(string id, WorkspaceViewModel workspaces, PanelSet panels, Platform platform)
        : base(id)
    {
        (_workspaces, _panels, _selected) = (workspaces, panels, workspaces.Current.Id);
        bool hasLogs = platform.Device.HasFlag(Capabilities.ClientLogs);
        Layers =
        [
            Marker(SystemMarkers.PointsOfInterest, Strings.MarkerPoints),
            Marker(SystemMarkers.Invasion, Strings.MarkerInvasion),
            Marker(SystemMarkers.JoveObservatories, Strings.MarkerObservatories),
            Marker(SystemMarkers.BlueStars, Strings.MarkerBlueStars),
            Marker(SystemMarkers.IceBelts, Strings.MarkerIce),
            Layer(Strings.ShowRegionNames, l => l.RegionNames, (l, isOn) => l with { RegionNames = isOn }),
            Layer(Strings.ShowConstellationBorders, l => l.ConstellationBorders, (l, isOn) => l with { ConstellationBorders = isOn }),
            .. !hasLogs ? Array.Empty<WorkspacePart>() :
            [
                Layer(Strings.CharacterNames, l => l.CharacterNames, (l, isOn) => l with { CharacterNames = isOn }),
                Layer(Strings.OfflineCharacters, l => l.OfflineCharacters, (l, isOn) => l with { OfflineCharacters = isOn }),
            ],
            Layer(Strings.PanelFleet, l => l.Fleet, (l, isOn) => l with { Fleet = isOn }),
            Layer(Strings.HomesOnMap, l => l.Homes, (l, isOn) => l with { Homes = isOn }),
            Layer(Strings.ClonesOnMap, l => l.Clones, (l, isOn) => l with { Clones = isOn }),
            Layer(Strings.BridgesTitle, l => l.Bridges, (l, isOn) => l with { Bridges = isOn }),
            Layer(Strings.HolesTitle, l => l.Holes, (l, isOn) => l with { Holes = isOn }),
            Layer(Strings.BeaconsTitle, l => l.Beacons, (l, isOn) => l with { Beacons = isOn }),
            Layer(Strings.WorkspaceRange, l => l.Range, (l, isOn) => l with { Range = isOn }),
        ];
        _starts = workspaces.StartChoices;
        Places = new(() => Layout, Arrange, panels, id => StartOf(id) is { } start ? _starts.FirstOrDefault(choice => choice.Value == start.Part)?.Name : null);
        MakeParts();
        workspaces.Changed += Refresh;
        OnDispose(() => workspaces.Changed -= Refresh);
    }

    public static PanelInfo Info(WorkspaceViewModel workspaces, PanelSet panels, Platform platform) => new(
        PanelId, () => Strings.Workspaces, Icons.Workspaces, id => new WorkspaceOptionsViewModel(id, workspaces, panels, platform), Capabilities.Docking);

    public IReadOnlyList<WorkspaceChoice> Choices => _workspaces.Choices;

    /// <summary>The workspace being edited. It need not be the current one.</summary>
    public WorkspaceChoice Selected
    {
        get => Choices.FirstOrDefault(choice => choice.Id == _selected) ?? _workspaces.Current;
        set
        {
            // While its items change, a drop-down sets null or its previous value. That is not a choice by the player.
            if (!_isNotifying && value is not null && value.Id != _selected)
            {
                Select(value.Id);
            }
        }
    }

    public string Name
    {
        get => Selected.Name;
        set
        {
            _workspaces.Rename(Selected.Id, value ?? "");

            // The name may have been empty or already taken.
            OnPropertyChanged();
        }
    }

    /// <summary>The player added this workspace, so it can be renamed and deleted.</summary>
    public bool IsOwn => _workspaces.IsOwn(Selected.Id);

    /// <summary>This workspace came with the app and has been changed.</summary>
    public bool IsChanged => _workspaces.IsChanged(Selected.Id);

    /// <summary>This workspace always follows what is on the screen.</summary>
    public bool IsCustom => Selected.Id == WorkspaceIds.Custom;

    /// <summary>The screen shows another workspace, whose contents can be copied into this one.</summary>
    public bool CanSaveScreen => !IsCustom && Selected.Id != _workspaces.Current.Id;

    public static string ArrangeHint => Strings.Format(Strings.WorkspaceArrange, Strings.WorkspaceTake);

    /// <summary>Where the workspace's panels are.</summary>
    public WorkspacePlaces Places { get; }

    /// <summary>All panels available on this device, and any additional maps open in this workspace.</summary>
    public IReadOnlyList<WorkspacePart> Panels { get; private set; } = [];

    /// <summary>The maps open in this workspace.</summary>
    public IReadOnlyList<WorkspaceMap> Maps { get; private set; } = [];

    public IReadOnlyList<WorkspacePart> Layers { get; }

    private SavedWorkspace Content => _workspaces.ContentOf(Selected.Id);

    private SavedLayout Layout => Content.Layout ?? SavedLayout.Default;

    /// <summary>A player who comes back to this page wants to edit what is on the screen.</summary>
    protected override void OnShown() => Select(_workspaces.Current.Id);

    [RelayCommand]
    private void Copy() => Select(_workspaces.Copy(Selected.Id));

    [RelayCommand]
    private void SaveScreenToWorkspace() => _workspaces.SaveScreenToWorkspace(Selected.Id);

    [RelayCommand]
    private void Reset() => _workspaces.Reset(Selected.Id);

    [RelayCommand]
    private void Delete()
    {
        _workspaces.Delete(Selected.Id);
        Select(_workspaces.Current.Id);
    }

    private void Select(string id)
    {
        _selected = id;
        Refresh();
    }

    private void Refresh()
    {
        // Only if they changed, so that a name being typed is kept. The list goes first, or a drop-down would not find the selected workspace in it.
        (WorkspaceChoice Selected, WorkspaceChoice[] Choices) now = (Selected, [.. Choices]);
        if (_told is not { } told || told.Selected != now.Selected || !told.Choices.SequenceEqual(now.Choices))
        {
            _told = now;
            _isNotifying = true;
            OnPropertyChanged(nameof(Choices));
            _isNotifying = false;
            OnPropertyChanged(nameof(Selected));
            OnPropertyChanged(nameof(Name));
        }

        foreach (string name in new[] { nameof(IsOwn), nameof(IsChanged), nameof(IsCustom), nameof(CanSaveScreen) })
        {
            OnPropertyChanged(name);
        }

        MakeParts();
        Places.Refresh();
        foreach (var part in Panels.Concat(Layers))
        {
            part.Refresh();
        }

        foreach (var map in Maps)
        {
            map.Refresh();
        }
    }

    /// <summary>Only recreates the parts if the list has changed, so that a check box that was just ticked keeps the keyboard focus.</summary>
    private void MakeParts()
    {
        string[] open = [.. Layout.Panels.Distinct()];
        string[] ids = [.. _panels.Available.SelectMany(info => open.Where(id => id != info.Id && _panels.Describe(id)?.Info == info).Order(StringComparer.Ordinal).Prepend(info.Id))];
        if (!ids.SequenceEqual(Panels.Select(panel => panel.Id)))
        {
            Panels = [.. ids.Select(id => new WorkspacePart(_panels.Describe(id)!.Value.Name, () => Layout.Panels.Contains(id), isOn => ShowPanel(id, isOn), id))];
            OnPropertyChanged(nameof(Panels));
        }

        string[] maps = [.. ids.Where(id => open.Contains(id) && _panels.Describe(id)!.Value.Info.Id == MapWorkspace.PanelId)];
        if (!maps.SequenceEqual(Maps.Select(map => map.Id)))
        {
            Maps = [.. maps.Select(id => new WorkspaceMap(id, _panels.Describe(id)!.Value.Name, _starts, () => StartOf(id)?.Part, part => SetStart(id, part), () => LookOf(id), look => SetLook(id, look), () => ShowPanel(id, false)))];
            OnPropertyChanged(nameof(Maps));
        }
    }

    private void ShowPanel(string id, bool isOn) => _workspaces.Edit(Selected.Id, w => w with
    {
        Layout = (w.Layout ?? SavedLayout.Default) is var layout && isOn ? layout.With(id, _panels.Describe(id)!.Value.Info.IsMain) : layout.Without(id),
    });

    /// <summary>Adds another map, as a tab in front of the others.</summary>
    [RelayCommand]
    private void AddMap() => _workspaces.Edit(Selected.Id, w =>
    {
        var layout = w.Layout ?? SavedLayout.Default;
        string id = PanelSet.NextId(MapWorkspace.PanelId, layout.Panels.ToHashSet());
        return w with { Layout = layout.With(id, isMain: true, inFront: true), Looks = WithLook(w, id, new()), Starts = WithStart(w, id, null) };
    });

    private void Arrange(Func<SavedLayout, SavedLayout> change) => _workspaces.Edit(Selected.Id, w =>
    {
        var before = w.Layout ?? SavedLayout.Default;
        var after = change(before);
        return after == before ? w : w with { Layout = after };
    });

    private MapStart? StartOf(string id) => Content.Starts?.GetValueOrDefault(id);

    private void SetStart(string id, MapPart? part) =>
        _workspaces.Edit(Selected.Id, w => w with { Starts = WithStart(w, id, part is { } to ? new(to.Region?.Value ?? 0, to.Warzone) : null) });

    private static Dictionary<string, MapStart>? WithStart(SavedWorkspace workspace, string id, MapStart? start)
    {
        var starts = (workspace.Starts ?? new Dictionary<string, MapStart>()).Where(other => other.Key != id).ToDictionary();
        if (start is not null)
        {
            starts[id] = start;
        }

        return starts.Count > 0 ? starts : null;
    }

    private MapLook LookOf(string id) => StartOf(id) is { Warzone: not null } start ? start.WarLook ?? MapWorkspace.WarLook : _workspaces.LookIn(Content, id);

    private void SetLook(string id, MapLook look) => _workspaces.Edit(Selected.Id, w => w.Starts?.GetValueOrDefault(id) is { Warzone: not null } start
        ? w with { Starts = WithStart(w, id, start with { WarLook = look }) }
        : w with { Looks = WithLook(w, id, look) });

    private static Dictionary<string, MapLook> WithLook(SavedWorkspace workspace, string id, MapLook look) =>
        new(workspace.Looks ?? new Dictionary<string, MapLook> { [MapWorkspace.PanelId] = new() }) { [id] = look };

    private WorkspacePart Marker(SystemMarkers marker, string name) =>
        Layer(name, l => l.Markers.HasFlag(marker), (l, isOn) => l.With(marker, isOn));

    private WorkspacePart Layer(string name, Func<MapLayers, bool> get, Func<MapLayers, bool, MapLayers> set) =>
        new(name, () => get(Content.Layers), isOn => _workspaces.Edit(Selected.Id, w => w with { Layers = set(w.Layers, isOn) }));
}

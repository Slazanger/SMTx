using CommunityToolkit.Mvvm.ComponentModel;
using SMTx.App.Alerts;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Map;

namespace SMTx.App.Workspaces;

/// <param name="Hint">What it is for.</param>
public sealed record WorkspaceChoice(string Id, string Name, string Hint)
{
    /// <summary>What a screen reader says.</summary>
    public override string ToString() => Name;
}

/// <summary>
/// Which workspace is in use, and what is in each. A saved one only changes where the player edits it, in the options: a change on the screen makes what is there
/// "Custom". The one in use lives in the ordinary settings, so nothing else has to know about workspaces; Custom waits in <see cref="AppSettings.OwnWorkspace"/>.
/// </summary>
public sealed class WorkspaceViewModel : ObservableObject, IDisposable
{
    private readonly SettingsService _settings;
    private readonly MapWorkspace _maps;
    private readonly Action _saveLayout;
    private readonly Action _loadLayout;
    private bool _isSwitching, _isTelling;

    /// <param name="saveLayout">Puts the places of the panels into the settings.</param>
    /// <param name="loadLayout">Puts the panels where the settings say.</param>
    public WorkspaceViewModel(SettingsService settings, MapWorkspace maps, Action saveLayout, Action loadLayout)
    {
        (_settings, _maps, _saveLayout, _loadLayout) = (settings, maps, saveLayout, loadLayout);
        settings.Changed += OnSettingsChanged;
        maps.LookChosen += MakeOwn;
    }

    /// <summary>What is in a workspace may have changed, or which one is in use.</summary>
    public event Action? Changed;

    public IReadOnlyList<WorkspaceChoice> Choices =>
    [
        new(WorkspaceIds.Explore, Strings.WorkspaceExplore, Strings.WorkspaceExploreHint),
        new(WorkspaceIds.Hunt, Strings.WorkspaceHunt, Strings.WorkspaceHuntHint),
        new(WorkspaceIds.Intel, Strings.PanelIntel, Strings.WorkspaceIntelHint),
        new(WorkspaceIds.Travel, Strings.WorkspaceTravel, Strings.WorkspaceTravelHint),
        new(WorkspaceIds.Strategic, Strings.WorkspaceStrategic, Strings.WorkspaceStrategicHint),
        new(WorkspaceIds.FactionWarfare, Strings.WorkspaceWar, Strings.WorkspaceWarHint),
        .. Stored.Where(own => own.Name is not null).Select(own => new WorkspaceChoice(own.Id, own.Name!, Strings.WorkspaceOwnHint)),
        new(WorkspaceIds.Custom, Strings.WorkspaceCustom, Strings.WorkspaceCustomHint),
    ];

    public WorkspaceChoice Current
    {
        get => Choices.FirstOrDefault(choice => choice.Id == _settings.Current.Workspace) ?? Choices[^1];
        set
        {
            // While its items change, a box sets null or what it had before. That is not a choice.
            if (!_isTelling && value is not null && value.Id != _settings.Current.Workspace)
            {
                Switch(value.Id);
            }
        }
    }

    /// <summary>The layout that the workspace in use has. Null for that of a new installation.</summary>
    public SavedLayout? UsualLayout => SavedAs(_settings.Current.Workspace).Layout;

    private IReadOnlyList<StoredWorkspace> Stored => _settings.Current.Workspaces ?? [];

    /// <summary>The workspace that Custom was made from by changing something, to save the changes there. Null while another is in use, or if it was deleted since.</summary>
    public WorkspaceChoice? Before => _settings.Current is { Workspace: WorkspaceIds.Custom, WorkspaceBefore: { } id } ? Choices.FirstOrDefault(choice => choice.Id == id) : null;

    /// <summary>The player added it, so it can have another name and be deleted.</summary>
    public bool IsOwn(string id) => Stored.Any(own => own.Id == id && own.Name is not null);

    /// <summary>It came with the app, and the player changed it.</summary>
    public bool IsChanged(string id) => Stored.Any(own => own.Id == id && own.Name is null);

    /// <summary>What is in a workspace.</summary>
    public SavedWorkspace ContentOf(string id)
    {
        var now = _settings.Current;
        return now.Workspace != id ? SavedAs(id)
            : id == WorkspaceIds.Custom ? SavedWorkspace.Of(now, _maps.Looks)

            // The screen knows the sizes of the panels better.
            : SavedAs(id) with { Layout = now.Layout };
    }

    /// <summary>What a map is about in a workspace. One that the workspace says nothing about stays as it is.</summary>
    public MapLook LookIn(SavedWorkspace content, string map) =>
        content.Looks is null ? map == MapWorkspace.PanelId ? new() : _maps.OwnLookOf(map) : content.Looks.TryGetValue(map, out var look) ? look : _maps.OwnLookOf(map);

    /// <summary>Everything that a map can open with. Null for where the player left it.</summary>
    public IReadOnlyList<Choice<MapPart?>> StartChoices =>
    [
        new(null, Strings.MapStartLeft),
        new(default(MapPart), Strings.WholeMap),
        .. MapViewModel.Warzones.Select(zone => new Choice<MapPart?>((MapPart)zone.Value, $"{Strings.Frontlines}: {zone.Name}")),
        .. _maps.Data.Regions.Where(region => !region.Hidden).Select(region => new Choice<MapPart?>((MapPart)(RegionId?)region.Id, region.Name.In(_maps.Language)))
            .OrderBy(choice => choice.Name, StringComparer.Create(Strings.Culture, ignoreCase: true)),
    ];

    /// <summary>Changes what is in a workspace. If it is in use, the screen follows.</summary>
    public void Edit(string id, Func<SavedWorkspace, SavedWorkspace> change)
    {
        // A panel that was moved a moment ago makes this Custom.
        _saveLayout();
        var before = ContentOf(id);
        var after = change(before);
        if (after != before)
        {
            Keep(id, before, after, settings => id == WorkspaceIds.Custom
                ? settings with { OwnWorkspace = settings.Workspace == id ? null : after }
                : (after.Layout == before.Layout ? settings : Forget(settings, id)) with { Workspaces = With(settings, new(id, after, NameOf(id))) });
        }
    }

    /// <summary>Makes a workspace that comes with the app as it came, with the usual sizes of its panels.</summary>
    public void Reset(string id)
    {
        if (id != WorkspaceIds.Custom && !IsOwn(id))
        {
            // A panel that was moved a moment ago makes this Custom.
            _saveLayout();
            Keep(id, ContentOf(id), WorkspacePresets.Of(id), settings => Forget(settings with { Workspaces = Without(settings, id) }, id));
        }
    }

    /// <summary>Saves what is in a workspace as another one. A copy of the one in use takes its place, as both look the same.</summary>
    /// <param name="name">Null for a usual one.</param>
    /// <returns>The ID of the new one.</returns>
    public string Copy(string id, string? name = null)
    {
        _saveLayout();
        string copy = Guid.NewGuid().ToString("N");
        var added = new StoredWorkspace(copy, ContentOf(id), Free(name?.Trim() is { Length: > 0 } wanted ? wanted : Strings.WorkspaceNewName, copy));
        Quietly(() => _settings.Change(s => s.Workspace == id ? Using(copy, s) with { Workspaces = With(s, added) } : s with { Workspaces = With(s, added) }));
        TellAll();
        return copy;
    }

    /// <summary>Puts what is on the screen into a workspace, which is then in use.</summary>
    public void TakeScreen(string id)
    {
        _saveLayout();
        if (id != WorkspaceIds.Custom && id != _settings.Current.Workspace)
        {
            var taken = new StoredWorkspace(id, SavedWorkspace.Of(_settings.Current, _maps.Looks), NameOf(id));
            Quietly(() => _settings.Change(s => Forget(Using(id, s) with { Workspaces = With(s, taken) }, id)));
            TellAll();
        }
    }

    /// <summary>Gives another name to a workspace that the player added.</summary>
    public void Rename(string id, string name)
    {
        if (IsOwn(id) && name.Trim() is { Length: > 0 } wanted && wanted != NameOf(id))
        {
            string free = Free(wanted, id);
            _settings.Change(s => s with { Workspaces = [.. (s.Workspaces ?? []).Select(own => own.Id == id ? own with { Name = free } : own)] });
            TellAll();
        }
    }

    /// <summary>Deletes a workspace that the player added. If it is in use, Custom comes back.</summary>
    public void Delete(string id)
    {
        if (!IsOwn(id))
        {
            return;
        }

        _saveLayout();
        if (_settings.Current.Workspace == id)
        {
            Switch(WorkspaceIds.Custom);
        }

        _settings.Change(s => Forget(s with { Workspaces = Without(s, id) }, id));
        TellAll();
    }

    /// <summary>The player changed something that belongs to a workspace, so what is on the screen is Custom now.</summary>
    public void MakeOwn()
    {
        if (!_isSwitching && _settings.Current.Workspace != WorkspaceIds.Custom)
        {
            Quietly(() => _settings.Change(s => s with { Workspace = WorkspaceIds.Custom, OwnWorkspace = null, WorkspaceBefore = s.Workspace }));
            OnPropertyChanged(nameof(Current));
        }

        if (!_isSwitching)
        {
            Changed?.Invoke();
        }
    }

    public void Dispose()
    {
        _settings.Changed -= OnSettingsChanged;
        _maps.LookChosen -= MakeOwn;
    }

    private void OnSettingsChanged(AppSettings before)
    {
        if (_isSwitching)
        {
            return;
        }

        if (SavedWorkspace.LayersOf(before) != SavedWorkspace.LayersOf(_settings.Current))
        {
            MakeOwn();
        }
        else if (before.Layout != _settings.Current.Layout)
        {
            Changed?.Invoke();
        }
    }

    private void Switch(string id)
    {
        // A panel that was moved a moment ago makes this Custom.
        _saveLayout();
        if (_settings.Current.Workspace != id)
        {
            var next = AsLeft(id);
            Quietly(() =>
            {
                _settings.Change(s => next.In(Using(id, Leave(s))));
                Show(next, isOtherLayout: true, _ => true);
            });
        }

        OnPropertyChanged(nameof(Current));
        Changed?.Invoke();
    }

    /// <summary>What was saved as a workspace, or what it comes with.</summary>
    private SavedWorkspace SavedAs(string id) =>
        (id == WorkspaceIds.Custom ? _settings.Current.OwnWorkspace : Stored.FirstOrDefault(own => own.Id == id)?.Content) ?? WorkspacePresets.Of(id);

    /// <summary>The same, with the sizes and tabs that the player left there, unless its panels are others now.</summary>
    private SavedWorkspace AsLeft(string id)
    {
        var saved = SavedAs(id);
        return saved.Layout is { } layout && _settings.Current.LeftWorkspaces?.GetValueOrDefault(id) is { } left && left.Of == layout.Arrangement ? saved with { Layout = left.Layout } : saved;
    }

    /// <summary>Remembers the sizes and tabs of the workspace in use. Custom has them anyway.</summary>
    private AppSettings Leave(AppSettings settings) => settings.Workspace != WorkspaceIds.Custom && settings.Layout is { } layout && SavedAs(settings.Workspace).Layout is { } usual
        ? settings with { LeftWorkspaces = new Dictionary<string, LeftWorkspace>(settings.LeftWorkspaces ?? new Dictionary<string, LeftWorkspace>()) { [settings.Workspace] = new(usual.Arrangement, layout) } }
        : settings;

    private static AppSettings Forget(AppSettings settings, string id) => settings.LeftWorkspaces?.ContainsKey(id) != true ? settings
        : settings with { LeftWorkspaces = settings.LeftWorkspaces.Where(left => left.Key != id).ToDictionary() };

    /// <summary>Settings that say another workspace is in use, with Custom set aside or taken back.</summary>
    private AppSettings Using(string id, AppSettings settings) => settings with
    {
        Workspace = id,
        OwnWorkspace = id == WorkspaceIds.Custom ? null : settings.Workspace == WorkspaceIds.Custom ? SavedWorkspace.Of(settings, _maps.Looks) : settings.OwnWorkspace,
    };

    /// <summary>Saves a changed workspace, and shows it if it is in use.</summary>
    private void Keep(string id, SavedWorkspace before, SavedWorkspace after, Func<AppSettings, AppSettings> save)
    {
        bool isInUse = _settings.Current.Workspace == id;
        Quietly(() =>
        {
            _settings.Change(s => isInUse ? after.In(save(s)) : save(s));
            if (isInUse)
            {
                Show(after, before.Layout != after.Layout, map => before.Starts?.GetValueOrDefault(map) != after.Starts?.GetValueOrDefault(map));
            }
        });
        Changed?.Invoke();
    }

    /// <param name="opens">Whether a map goes to what it opens with. Otherwise it stays where it is.</param>
    private void Show(SavedWorkspace content, bool isOtherLayout, Func<string, bool> opens)
    {
        _maps.SetLooks(content.Looks);
        _maps.SetStarts(content.Starts, opens);
        if (isOtherLayout)
        {
            _loadLayout();
        }

        // Otherwise a crash would leave the looks of one workspace in another.
        _maps.SaveViews();
    }

    /// <summary>Does something that is no change by the player on the screen.</summary>
    private void Quietly(Action change)
    {
        bool before = _isSwitching;
        _isSwitching = true;
        try
        {
            change();
        }
        finally
        {
            _isSwitching = before;
        }
    }

    private void TellAll()
    {
        _isTelling = true;
        OnPropertyChanged(nameof(Choices));
        _isTelling = false;
        OnPropertyChanged(nameof(Current));
        Changed?.Invoke();
    }

    private string? NameOf(string id) => Stored.FirstOrDefault(own => own.Id == id)?.Name;

    /// <summary>A name that no other workspace has, so that the player can tell them apart.</summary>
    private string Free(string name, string id)
    {
        var taken = Choices.Where(choice => choice.Id != id).Select(choice => choice.Name).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        string free = name;
        for (int number = 2; taken.Contains(free); number++)
        {
            free = $"{name} {number}";
        }

        return free;
    }

    private static IReadOnlyList<StoredWorkspace> With(AppSettings settings, StoredWorkspace changed)
    {
        var stored = settings.Workspaces ?? [];
        return stored.Any(own => own.Id == changed.Id) ? [.. stored.Select(own => own.Id == changed.Id ? changed : own)] : [.. stored, changed];
    }

    private static IReadOnlyList<StoredWorkspace> Without(AppSettings settings, string id) => [.. (settings.Workspaces ?? []).Where(own => own.Id != id)];
}

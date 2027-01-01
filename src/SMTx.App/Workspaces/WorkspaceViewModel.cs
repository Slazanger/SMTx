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

/// <param name="Hint">What the workspace is for.</param>
public sealed record WorkspaceChoice(string Id, string Name, string Hint)
{
    /// <summary>The text that a screen reader reads out.</summary>
    public override string ToString() => Name;
}

/// <summary>
/// Which workspace is in use, and what each one contains. A saved workspace only changes when the player edits it in the options: a change on the screen turns
/// the current state into "Custom". The workspace in use lives in the ordinary settings, so nothing else has to know about workspaces. Meanwhile, Custom
/// is kept in <see cref="AppSettings.OwnWorkspace"/>.
/// </summary>
public sealed class WorkspaceViewModel : ObservableObject, IDisposable
{
    private readonly SettingsService _settings;
    private readonly MapWorkspace _maps;
    private readonly Action _saveLayout;
    private readonly Action _loadLayout;
    private bool _isSwitching, _isNotifying;

    /// <param name="saveLayout">Saves the positions of the panels to the settings.</param>
    /// <param name="loadLayout">Arranges the panels as the settings say.</param>
    public WorkspaceViewModel(SettingsService settings, MapWorkspace maps, Action saveLayout, Action loadLayout)
    {
        (_settings, _maps, _saveLayout, _loadLayout) = (settings, maps, saveLayout, loadLayout);
        settings.Changed += OnSettingsChanged;
        maps.LookChosen += MakeOwn;
    }

    /// <summary>The contents of a workspace, or the choice of workspace, may have changed.</summary>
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
            // While its items change, a drop-down sets null or its previous value. That is not a choice by the player.
            if (!_isNotifying && value is not null && value.Id != _settings.Current.Workspace)
            {
                Switch(value.Id);
            }
        }
    }

    /// <summary>The saved layout of the workspace in use. Null for the layout of a new installation.</summary>
    public SavedLayout? DefaultLayout => SavedAs(_settings.Current.Workspace).Layout;

    private IReadOnlyList<StoredWorkspace> Stored => _settings.Current.Workspaces ?? [];

    /// <summary>
    /// The workspace that became Custom when the player changed something, so that the changes can be saved to it.
    /// Null while another workspace is in use, or if it has since been deleted.
    /// </summary>
    public WorkspaceChoice? Before => _settings.Current is { Workspace: WorkspaceIds.Custom, WorkspaceBefore: { } id } ? Choices.FirstOrDefault(choice => choice.Id == id) : null;

    /// <summary>The player added this workspace, so it can be renamed and deleted.</summary>
    public bool IsOwn(string id) => Stored.Any(own => own.Id == id && own.Name is not null);

    /// <summary>This workspace came with the app, and the player changed it.</summary>
    public bool IsChanged(string id) => Stored.Any(own => own.Id == id && own.Name is null);

    /// <summary>The contents of a workspace.</summary>
    public SavedWorkspace ContentOf(string id)
    {
        var now = _settings.Current;
        return now.Workspace != id ? SavedAs(id)
            : id == WorkspaceIds.Custom ? SavedWorkspace.Of(now, _maps.Looks)

            // The sizes of the panels on the screen are more up to date.
            : SavedAs(id) with { Layout = now.Layout };
    }

    /// <summary>What a map shows in a workspace. A map that the workspace does not mention stays as it is.</summary>
    public MapLook LookIn(SavedWorkspace content, string map) =>
        content.Looks is null ? map == MapWorkspace.PanelId ? new() : _maps.OwnLookOf(map) : content.Looks.TryGetValue(map, out var look) ? look : _maps.OwnLookOf(map);

    /// <summary>Everything that a map can open with. Null for wherever the player left it.</summary>
    public IReadOnlyList<Choice<MapPart?>> StartChoices =>
    [
        new(null, Strings.MapStartLeft),
        new(default(MapPart), Strings.WholeMap),
        .. MapViewModel.Warzones.Select(zone => new Choice<MapPart?>((MapPart)zone.Value, $"{Strings.Frontlines}: {zone.Name}")),
        .. _maps.Data.Regions.Where(region => !region.Hidden).Select(region => new Choice<MapPart?>((MapPart)(RegionId?)region.Id, region.Name.In(_maps.Language)))
            .OrderBy(choice => choice.Name, StringComparer.Create(Strings.Culture, ignoreCase: true)),
    ];

    /// <summary>Changes the contents of a workspace. If it is in use, the screen is updated too.</summary>
    public void Edit(string id, Func<SavedWorkspace, SavedWorkspace> change)
    {
        // If a panel was moved a moment ago, this turns the workspace into Custom.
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

    /// <summary>Resets a workspace that comes with the app to its original state, including the sizes of its panels.</summary>
    public void Reset(string id)
    {
        if (id != WorkspaceIds.Custom && !IsOwn(id))
        {
            // If a panel was moved a moment ago, this turns the workspace into Custom.
            _saveLayout();
            Keep(id, ContentOf(id), WorkspacePresets.Of(id), settings => Forget(settings with { Workspaces = Without(settings, id) }, id));
        }
    }

    /// <summary>Saves the contents of a workspace as a new one. A copy of the workspace in use replaces it on the screen, as both look the same.</summary>
    /// <param name="name">Null for a default name.</param>
    /// <returns>The ID of the new workspace.</returns>
    public string Copy(string id, string? name = null)
    {
        _saveLayout();
        string copy = Guid.NewGuid().ToString("N");
        var added = new StoredWorkspace(copy, ContentOf(id), Free(name?.Trim() is { Length: > 0 } wanted ? wanted : Strings.WorkspaceNewName, copy));
        Quietly(() => _settings.Change(s => s.Workspace == id ? Using(copy, s) with { Workspaces = With(s, added) } : s with { Workspaces = With(s, added) }));
        NotifyChanged();
        return copy;
    }

    /// <summary>Saves what is on the screen to a workspace, and switches to that workspace.</summary>
    public void SaveScreenToWorkspace(string id)
    {
        _saveLayout();
        if (id != WorkspaceIds.Custom && id != _settings.Current.Workspace)
        {
            var taken = new StoredWorkspace(id, SavedWorkspace.Of(_settings.Current, _maps.Looks), NameOf(id));
            Quietly(() => _settings.Change(s => Forget(Using(id, s) with { Workspaces = With(s, taken) }, id)));
            NotifyChanged();
        }
    }

    /// <summary>Renames a workspace that the player added.</summary>
    public void Rename(string id, string name)
    {
        if (IsOwn(id) && name.Trim() is { Length: > 0 } wanted && wanted != NameOf(id))
        {
            string free = Free(wanted, id);
            _settings.Change(s => s with { Workspaces = [.. (s.Workspaces ?? []).Select(own => own.Id == id ? own with { Name = free } : own)] });
            NotifyChanged();
        }
    }

    /// <summary>Deletes a workspace that the player added. If it is in use, the app goes back to Custom.</summary>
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
        NotifyChanged();
    }

    /// <summary>The player changed something that belongs to a workspace, so the screen now shows Custom.</summary>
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

        if (before.Layers != _settings.Current.Layers)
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
        // If a panel was moved a moment ago, this turns the workspace into Custom.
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

    /// <summary>A workspace as it was saved, or as it came with the app.</summary>
    private SavedWorkspace SavedAs(string id) =>
        (id == WorkspaceIds.Custom ? _settings.Current.OwnWorkspace : Stored.FirstOrDefault(own => own.Id == id)?.Content) ?? WorkspacePresets.Of(id);

    /// <summary>The saved workspace with the sizes and tabs as the player left them, unless its panels have changed since.</summary>
    private SavedWorkspace AsLeft(string id)
    {
        var saved = SavedAs(id);
        return saved.Layout is { } layout && _settings.Current.LeftWorkspaces?.GetValueOrDefault(id) is { } left && left.Of == layout.Arrangement ? saved with { Layout = left.Layout } : saved;
    }

    /// <summary>Remembers the sizes and tabs of the workspace in use. Custom keeps them anyway.</summary>
    private AppSettings Leave(AppSettings settings) => settings.Workspace != WorkspaceIds.Custom && settings.Layout is { } layout && SavedAs(settings.Workspace).Layout is { } usual
        ? settings with { LeftWorkspaces = new Dictionary<string, LeftWorkspace>(settings.LeftWorkspaces ?? new Dictionary<string, LeftWorkspace>()) { [settings.Workspace] = new(usual.Arrangement, layout) } }
        : settings;

    private static AppSettings Forget(AppSettings settings, string id) => settings.LeftWorkspaces?.ContainsKey(id) != true ? settings
        : settings with { LeftWorkspaces = settings.LeftWorkspaces.Where(left => left.Key != id).ToDictionary() };

    /// <summary>The settings with another workspace in use, and with Custom set aside or taken back.</summary>
    private AppSettings Using(string id, AppSettings settings) => settings with
    {
        Workspace = id,
        OwnWorkspace = id == WorkspaceIds.Custom ? null : settings.Workspace == WorkspaceIds.Custom ? SavedWorkspace.Of(settings, _maps.Looks) : settings.OwnWorkspace,
    };

    /// <summary>Saves a changed workspace, and updates the screen if it is in use.</summary>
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

        // Otherwise a crash would leave one workspace with the looks of another.
        _maps.SaveViews();
    }

    /// <summary>Makes a change that does not count as the player changing something on the screen.</summary>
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

    private void NotifyChanged()
    {
        _isNotifying = true;
        OnPropertyChanged(nameof(Choices));
        _isNotifying = false;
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

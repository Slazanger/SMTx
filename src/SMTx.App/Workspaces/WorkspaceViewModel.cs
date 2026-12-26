using CommunityToolkit.Mvvm.ComponentModel;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.Settings;

namespace SMTx.App.Workspaces;

/// <param name="Hint">What it is for.</param>
public sealed record WorkspaceChoice(WorkspaceKind Kind, string Name, string Hint)
{
    /// <summary>What a screen reader says.</summary>
    public override string ToString() => Name;
}

/// <summary>
/// Which workspace is in use. All but the player's own are always as they came, so a change in one of them makes what is on the screen the player's own. The one
/// in use lives in the ordinary settings, so nothing else has to know about workspaces; the player's own waits in <see cref="AppSettings.OwnWorkspace"/>.
/// </summary>
public sealed class WorkspaceViewModel : ObservableObject, IDisposable
{
    private readonly SettingsService _settings;
    private readonly MapWorkspace _maps;
    private readonly Action _saveLayout;
    private readonly Action _loadLayout;
    private bool _isSwitching;

    /// <param name="saveLayout">Puts the places of the panels into the settings.</param>
    /// <param name="loadLayout">Puts the panels where the settings say.</param>
    public WorkspaceViewModel(SettingsService settings, MapWorkspace maps, Action saveLayout, Action loadLayout)
    {
        (_settings, _maps, _saveLayout, _loadLayout) = (settings, maps, saveLayout, loadLayout);
        settings.Changed += OnSettingsChanged;
        maps.LookChosen += MakeOwn;
    }

    public IReadOnlyList<WorkspaceChoice> Choices { get; } =
    [
        new(WorkspaceKind.Explore, Strings.WorkspaceExplore, Strings.WorkspaceExploreHint),
        new(WorkspaceKind.Hunt, Strings.WorkspaceHunt, Strings.WorkspaceHuntHint),
        new(WorkspaceKind.Intel, Strings.PanelIntel, Strings.WorkspaceIntelHint),
        new(WorkspaceKind.Sovereignty, Strings.PanelSovereignty, Strings.WorkspaceSovereigntyHint),
        new(WorkspaceKind.Travel, Strings.WorkspaceTravel, Strings.WorkspaceTravelHint),
        new(WorkspaceKind.Custom, Strings.WorkspaceCustom, Strings.WorkspaceCustomHint),
    ];

    public WorkspaceChoice Current
    {
        get => Choices.FirstOrDefault(choice => choice.Kind == _settings.Current.Workspace) ?? Choices[^1];
        set
        {
            // A box sets null while its items change. That is not a choice.
            if (value is not null && value.Kind != _settings.Current.Workspace)
            {
                Switch(value.Kind);
            }
        }
    }

    /// <summary>The player changed something that belongs to a workspace, so what is on the screen is their own now.</summary>
    public void MakeOwn()
    {
        if (!_isSwitching && _settings.Current.Workspace != WorkspaceKind.Custom)
        {
            _settings.Change(s => s with { Workspace = WorkspaceKind.Custom, OwnWorkspace = null });
            OnPropertyChanged(nameof(Current));
        }
    }

    public void Dispose()
    {
        _settings.Changed -= OnSettingsChanged;
        _maps.LookChosen -= MakeOwn;
    }

    private void OnSettingsChanged(AppSettings before)
    {
        if (SavedWorkspace.LayersOf(before) != SavedWorkspace.LayersOf(_settings.Current))
        {
            MakeOwn();
        }
    }

    private void Switch(WorkspaceKind kind)
    {
        // A panel that was moved a moment ago makes this the player's own.
        _saveLayout();
        var now = _settings.Current;
        if (now.Workspace == kind)
        {
            return;
        }

        var own = now.Workspace == WorkspaceKind.Custom ? SavedWorkspace.Of(now, _maps.Looks) : now.OwnWorkspace;
        var next = kind == WorkspaceKind.Custom ? own ?? WorkspacePresets.Of(kind) : WorkspacePresets.Of(kind);
        _isSwitching = true;
        try
        {
            _settings.Change(s => next.In(s) with { Workspace = kind, OwnWorkspace = kind == WorkspaceKind.Custom ? null : own });
            _maps.SetLooks(next.Looks);
            _loadLayout();

            // Otherwise a crash would leave the looks of one workspace in another.
            _maps.SaveViews();
        }
        finally
        {
            _isSwitching = false;
        }

        OnPropertyChanged(nameof(Current));
    }
}

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Resources;

namespace SMTx.App.Workspaces;

/// <summary>A workspace that can be picked with one click.</summary>
public sealed partial class WorkspaceTab(WorkspaceChoice choice, IRelayCommand pick) : ObservableObject
{
    public WorkspaceChoice Choice { get; } = choice;

    public IRelayCommand Pick { get; } = pick;

    [ObservableProperty]
    public partial bool IsCurrent { get; set; }

    public string Name => Choice.Name;

    public string Hint => Choice.Hint;
}

/// <summary>The bar above the panels, for picking a workspace and for saving, naming and resetting it. Everything else about workspaces is in the options.</summary>
public sealed partial class WorkspaceBarViewModel : ObservableObject, IDisposable
{
    private readonly WorkspaceViewModel _workspaces;
    private readonly Navigation _navigation;
    private string? _named;

    public WorkspaceBarViewModel(WorkspaceViewModel workspaces, Navigation navigation)
    {
        (_workspaces, _navigation) = (workspaces, navigation);
        workspaces.Changed += Refresh;
        workspaces.PropertyChanged += OnWorkspacesChanged;
        Refresh();
    }

    /// <summary>For the drop-down that replaces the tabs when there is little room.</summary>
    public WorkspaceViewModel Workspaces => _workspaces;

    /// <summary>The workspaces that come with the app, plus the current one if it is not among them.</summary>
    public IReadOnlyList<WorkspaceTab> Tabs { get; private set; } = [];

    /// <summary>The workspaces without a tab: Custom, and the ones that the player added.</summary>
    public IReadOnlyList<WorkspaceTab> Others { get; private set; } = [];

    public bool HasOthers => Others.Count > 0;

    /// <summary>The player changed a workspace on the screen, and can save the changes to it.</summary>
    public bool CanSave => _workspaces.Before is not null;

    public string? SaveText => _workspaces.Before is { } before ? Strings.Format(Strings.WorkspaceSaveIn, before.Name) : null;

    /// <summary>The current workspace came with the app, so it can be reset.</summary>
    public bool CanReset => _workspaces.Current.Id != WorkspaceIds.Custom && !_workspaces.IsOwn(_workspaces.Current.Id);

    /// <summary>The current workspace was added by the player.</summary>
    public bool CanRename => _workspaces.IsOwn(_workspaces.Current.Id);

    /// <summary>The name for a new workspace, or a new name for the current one.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveAsCommand), nameof(RenameCommand))]
    public partial string Name { get; set; } = "";

    private bool HasName => !string.IsNullOrWhiteSpace(Name);

    public void Dispose()
    {
        _workspaces.Changed -= Refresh;
        _workspaces.PropertyChanged -= OnWorkspacesChanged;
    }

    [RelayCommand]
    private void Save()
    {
        if (_workspaces.Before is { } before)
        {
            _workspaces.SaveScreenToWorkspace(before.Id);
        }
    }

    [RelayCommand(CanExecute = nameof(HasName))]
    private void SaveAs() => _workspaces.Copy(_workspaces.Current.Id, Name);

    [RelayCommand(CanExecute = nameof(HasName))]
    private void Rename() => _workspaces.Rename(_workspaces.Current.Id, Name);

    [RelayCommand]
    private void Reset() => _workspaces.Reset(_workspaces.Current.Id);

    [RelayCommand]
    private void Edit() => _navigation.ShowOptions(WorkspaceOptionsViewModel.PanelId);

    private void OnWorkspacesChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        var current = _workspaces.Current;
        var all = _workspaces.Choices;

        // This also runs whenever a panel moves, and new lists would recreate the buttons.
        WorkspaceChoice[] tabs = [.. all.Where(IsTab)], others = [.. all.Where(choice => !IsTab(choice))];
        if (!Tabs.Select(tab => tab.Choice).SequenceEqual(tabs) || !Others.Select(tab => tab.Choice).SequenceEqual(others))
        {
            (Tabs, Others) = ([.. tabs.Select(Make)], [.. others.Select(Make)]);
        }

        foreach (var tab in Tabs)
        {
            tab.IsCurrent = tab.Choice == current;
        }

        string name = _workspaces.IsOwn(current.Id) ? current.Name : "";
        if (_named != name)
        {
            _named = Name = name;
        }

        OnPropertyChanged(string.Empty);

        bool IsTab(WorkspaceChoice choice) => WorkspaceIds.Presets.Contains(choice.Id) || choice == current;
    }

    private WorkspaceTab Make(WorkspaceChoice choice) => new(choice, new RelayCommand(() => _workspaces.Current = choice));
}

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

/// <summary>What is above the panels to pick a workspace and to save, name and reset it. Everything else about them is in the options.</summary>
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

    /// <summary>For the box that takes the place of the tabs where there is little room.</summary>
    public WorkspaceViewModel Workspaces => _workspaces;

    /// <summary>Those that come with the app, and the one in use if it is another.</summary>
    public IReadOnlyList<WorkspaceTab> Tabs { get; private set; } = [];

    /// <summary>Those that are no tab: Custom, and what the player added.</summary>
    public IReadOnlyList<WorkspaceTab> Others { get; private set; } = [];

    public bool HasOthers => Others.Count > 0;

    /// <summary>The player changed a workspace on the screen, and can put that into it.</summary>
    public bool CanSave => _workspaces.Before is not null;

    public string? SaveText => _workspaces.Before is { } before ? Strings.Format(Strings.WorkspaceSaveIn, before.Name) : null;

    /// <summary>The one in use came with the app, so it can be as it was.</summary>
    public bool CanReset => _workspaces.Current.Id != WorkspaceIds.Custom && !_workspaces.IsOwn(_workspaces.Current.Id);

    /// <summary>The player added the one in use.</summary>
    public bool CanRename => _workspaces.IsOwn(_workspaces.Current.Id);

    /// <summary>A name for a new workspace, or another one for that in use.</summary>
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
            _workspaces.TakeScreen(before.Id);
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

        // This also hears about every panel that moves, and new lists would make new buttons.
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

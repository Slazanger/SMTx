using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Details;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Shell;
using SMTx.App.Travel;
using SMTx.App.World;
using SMTx.Core.Maps;

namespace SMTx.App.Companion;

/// <summary>Where the open page is shown: beside the map or in place of it.</summary>
public enum PagePlace
{
    /// <summary>Only the map is shown.</summary>
    Nowhere,

    /// <summary>Beside the map, on a wide screen.</summary>
    Beside,

    /// <summary>Fills a narrow screen, in place of the map.</summary>
    Everything,

    /// <summary>Slides up from the bottom, over the map.</summary>
    Sheet,
}

/// <summary>One of the pages that are always a tap away.</summary>
public sealed partial class CompanionTab(string name, string icon, Action open) : ObservableObject
{
    public string Name => name;

    public string Icon => icon;

    [ObservableProperty]
    public partial bool IsCurrent { get; set; }

    [RelayCommand]
    private void Open() => open();
}

/// <summary>The list of everything that does not have a tab.</summary>
public sealed record MorePage(IReadOnlyList<PanelMenuItem> Items);

/// <summary>
/// Decides what is shown where on phones, tablets and in browsers (decision 0003). There is one map and at most one page. Wide screens show both, narrow ones
/// only one of them, except for a system's details,
/// which are a sheet over the map. Knows nothing about sizes: the view says whether there is room for two.
/// </summary>
public sealed partial class CompanionViewModel : ObservableObject, IDisposable
{
    public const string MoreId = "more", OptionsId = "options", CharactersId = "characters";

    private readonly ShellViewModel _shell;
    private readonly MorePage _more;
    private readonly Dictionary<string, CompanionTab> _tabs;

    public CompanionViewModel(ShellViewModel shell)
    {
        _shell = shell;
        Map = shell.Panels.Find(MapWorkspace.PanelId)!.Content;
        ((MapViewModel)Map).Activate(); // the only map, even if another was last in use elsewhere
        string[] withTab = [MapWorkspace.PanelId, DetailsViewModel.PanelId, RouteViewModel.PanelId, KillsViewModel.PanelId];
        _more = new MorePage(
        [
            .. shell.Panels.Available.Where(panel => !withTab.Contains(panel.Id)).Select(panel => new PanelMenuItem(panel.Name(), panel.Icon, new RelayCommand(() => Show(panel.Id)))),
            new(Strings.Rewind, Icons.Clock, new RelayCommand(ToggleRewind)),
            new(Strings.PanelCharacters, Icons.Characters, new RelayCommand(() => shell.Navigation.ShowCharacters())),
            new(Strings.Options, Icons.Preferences, new RelayCommand(() => shell.Navigation.ShowOptions())),
        ]);
        _tabs = new()
        {
            [MapWorkspace.PanelId] = new(Strings.PanelMap, Icons.Map, () => Show(null)),
            [DetailsViewModel.PanelId] = Tab(DetailsViewModel.PanelId, Strings.PanelDetails, Icons.Details),
            [RouteViewModel.PanelId] = Tab(RouteViewModel.PanelId, Strings.PanelRoute, Icons.Route),
            [KillsViewModel.PanelId] = Tab(KillsViewModel.PanelId, Strings.PanelKills, Icons.Kills),
            [MoreId] = Tab(MoreId, Strings.CompanionMore, Icons.More),
        };
        shell.Navigation.PanelRequested += OnPanelRequested;
        shell.Navigation.SystemRequested += OnSystemRequested;
        shell.Navigation.UniverseRequested += OnSystemRequested;
        shell.Navigation.ConstellationRequested += OnConstellationRequested;
        shell.Navigation.RegionRequested += OnRegionRequested;
        shell.Navigation.SelectionChanged += OnSelectionChanged;
        shell.Options.Requested += OnOptionsRequested;
        shell.Characters.Requested += OnCharactersRequested;
        Look();

        // Tapping the tab of the page beside the map a second time closes the page to make room for the map.
        CompanionTab Tab(string id, string name, string icon) => new(name, icon, () => Show(IsWide && TabOf(PageId) == id ? null : id));
    }

    /// <summary>Raised when a different page is shown, or when the page moves.</summary>
    public event Action? Changed;

    public PanelViewModel Map { get; }

    /// <summary>The ID of a panel, or one of the constants here. Null if only the map is shown.</summary>
    public string? PageId { get; private set; }

    /// <summary>The content of the page. Null if only the map is shown.</summary>
    public object? Page => PageId switch
    {
        null => null,
        MoreId => _more,
        OptionsId => _shell.Options,
        CharactersId => _shell.Characters,
        _ => _shell.Panels.Find(PageId)!.Content,
    };

    public string PageName => PageId switch
    {
        null => "",
        MoreId => Strings.CompanionMore,
        OptionsId => Strings.Options,
        CharactersId => Strings.PanelCharacters,
        _ => _shell.Panels.Describe(PageId)!.Value.Name,
    };

    public PagePlace Place => PageId is null ? PagePlace.Nowhere : IsWide ? PagePlace.Beside : PageId == DetailsViewModel.PanelId ? PagePlace.Sheet : PagePlace.Everything;

    public bool IsMapShown => Place != PagePlace.Everything;

    /// <summary>Whether the page was reached from the list of everything else, and so has a way back to it.</summary>
    public bool CanGoBack => PageId is not null && TabOf(PageId) == MoreId && PageId != MoreId;

    /// <summary>Whether there is room for the map and a page side by side.</summary>
    public bool IsWide
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(Tabs));
                Look();
            }
        }
    }

    /// <summary>A wide screen always shows the map, and on a narrow one the details are opened from the map, so neither needs a tab there.</summary>
    public IReadOnlyList<CompanionTab> Tabs => [.. _tabs.Where(tab => tab.Key != (IsWide ? MapWorkspace.PanelId : DetailsViewModel.PanelId)).Select(tab => tab.Value)];

    /// <param name="id">See <see cref="PageId"/>. Does nothing for a panel that this device does not have.</param>
    public void Show(string? id)
    {
        if (id is not (null or MoreId or OptionsId or CharactersId) && _shell.Panels.Describe(id) is null)
        {
            return;
        }

        if (id == PageId)
        {
            return;
        }

        string? before = PageId;
        PageId = id;
        if (before == OptionsId)
        {
            _shell.Options.Close();
        }
        else if (before == CharactersId)
        {
            _shell.Characters.Close();
        }

        Look();
    }

    /// <summary>Called when the player has tapped the map and the selection is up to date.</summary>
    public void OnMapTapped()
    {
        if (_shell.Navigation.Selected is not null)
        {
            Show(DetailsViewModel.PanelId);
        }
    }

    /// <summary>Goes back one step, as with a phone's back button.</summary>
    /// <returns>False if there is nothing to go back from, so that the system can leave the app.</returns>
    public bool GoBack()
    {
        if (_shell.Find.IsOpen)
        {
            _shell.Find.Close();
            return true;
        }

        if (PageId is null)
        {
            return false;
        }

        Show(CanGoBack ? MoreId : null);
        return true;
    }

    public void Dispose()
    {
        _shell.Navigation.PanelRequested -= OnPanelRequested;
        _shell.Navigation.SystemRequested -= OnSystemRequested;
        _shell.Navigation.UniverseRequested -= OnSystemRequested;
        _shell.Navigation.ConstellationRequested -= OnConstellationRequested;
        _shell.Navigation.RegionRequested -= OnRegionRequested;
        _shell.Navigation.SelectionChanged -= OnSelectionChanged;
        _shell.Options.Requested -= OnOptionsRequested;
        _shell.Characters.Requested -= OnCharactersRequested;
    }

    [RelayCommand]
    private void Back() => GoBack();

    [RelayCommand]
    private void ClosePage() => Show(null);

    private static string TabOf(string? id) => id switch
    {
        null => MapWorkspace.PanelId,
        DetailsViewModel.PanelId or RouteViewModel.PanelId or KillsViewModel.PanelId => id,
        _ => MoreId,
    };

    // Playback is shown on the map.
    private void ToggleRewind()
    {
        ShowMap();
        _shell.Rewind.ToggleCommand.Execute(null);
    }

    /// <summary>Makes sure that the map is visible. A page beside it may stay.</summary>
    private void ShowMap()
    {
        if (!IsMapShown)
        {
            Show(null);
        }
    }

    private void OnPanelRequested(string id)
    {
        if (id == MapWorkspace.PanelId)
        {
            ShowMap();
        }
        else
        {
            Show(id);
        }
    }

    private void OnSystemRequested(SystemId system) => ShowMap();

    private void OnConstellationRequested(ConstellationId constellation) => ShowMap();

    private void OnRegionRequested(RegionId region) => ShowMap();

    // An empty sheet would only be in the way.
    private void OnSelectionChanged()
    {
        if (_shell.Navigation.Selected is null && Place == PagePlace.Sheet)
        {
            Show(null);
        }
    }

    private void OnOptionsRequested() => Show(OptionsId);

    private void OnCharactersRequested() => Show(CharactersId);

    private void Look()
    {
        string current = Place == PagePlace.Sheet ? MapWorkspace.PanelId : TabOf(PageId);
        foreach (var (id, tab) in _tabs)
        {
            tab.IsCurrent = id == current;
        }

        OnPropertyChanged(nameof(PageName));
        OnPropertyChanged(nameof(CanGoBack));
        Changed?.Invoke();
    }
}

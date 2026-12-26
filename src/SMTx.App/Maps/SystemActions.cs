using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Travel;
using SMTx.App.World;
using SMTx.Core.Maps;

namespace SMTx.App.Maps;

/// <summary>
/// What a player can do with the selected system. The right-click menu and the details panel offer the same list, so that
/// nothing needs a right button.
/// </summary>
public sealed partial class SystemActions : ObservableObject, IDisposable
{
    private readonly MapWorkspace _maps;
    private readonly LiveData _live;
    private readonly TravelService _travel;
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;
    private readonly ISystemServices _services;
    private readonly Action<string> _notify;

    public SystemActions(MapWorkspace maps, LiveData live, TravelService travel, Navigation navigation, SettingsService settings, ISystemServices services, Action<string> notify)
    {
        (_maps, _live, _travel, _navigation, _settings, _services, _notify) = (maps, live, travel, navigation, settings, services, notify);
        navigation.SelectionChanged += OnSelectionChanged;
        settings.Changed += OnSettingsChanged;
        travel.Jumps.Changed += OnJumpsChanged;
        live.CharactersChanged += TellWho;
    }

    /// <summary>The name of the selected system, or an empty text.</summary>
    public string Name => System?.Name.In(_maps.Language) ?? "";

    /// <summary>What <see cref="ToggleBookmarkCommand"/> would do.</summary>
    public string BookmarkText => System is { } system && _settings.Find(system.Id) is not null ? Strings.RemoveBookmark : Strings.AddBookmark;

    /// <summary>What <see cref="SetDestinationCommand"/> would do. With several characters it says for whom.</summary>
    public string DestinationText => For(Strings.SetDestination, Strings.SetDestinationFor);

    public string WaypointText => For(Strings.AddWaypoint, Strings.AddWaypointFor);

    /// <summary>There are several characters to choose from.</summary>
    public bool HasSeveral => _live.Characters.Length > 1;

    public string ClearText => For(Strings.ClearRoute, Strings.ClearRouteFor);

    /// <summary>What <see cref="AvoidCommand"/> would do.</summary>
    public string AvoidText => TextOf(System?.Id.Value, Name);

    public string AvoidConstellationText => TextOf(System?.Constellation.Value, System is { } system ? _maps.Data[system.Constellation].Name.In(_maps.Language) : "");

    public string AvoidRegionText => TextOf(System?.Region.Value, System is { } system ? _maps.Data[system.Region].Name.In(_maps.Language) : "");

    /// <summary>What <see cref="ToggleReachCommand"/> would do.</summary>
    public string ReachText => ShowsReach ? Strings.JumpHideFrom : Strings.JumpShowFrom;

    // Whether what these commands turn on is on now. It stays on until the player turns it off.
    public bool AvoidsSystem => IsAvoided(System?.Id.Value);

    public bool AvoidsConstellation => IsAvoided(System?.Constellation.Value);

    public bool AvoidsRegion => IsAvoided(System?.Region.Value);

    public bool ShowsReach => System is { } system && _travel.Jumps.Origins.Contains(system.Id);

    private bool CanJump => System is { } system && (_travel.Jumps.Stops.IsEmpty || _travel.Jumps.CanJumpInto(system.Id));

    private SolarSystem? System => _navigation.Selected is { } id ? _maps.Data.Find(id) : null;

    private bool HasSystem => System is not null;

    // Always in English, as in SMT: other tools and most players do not know the translated names.
    [RelayCommand(CanExecute = nameof(HasSystem))]
    private Task CopyName() => CopyAsync(System!.Name.English);

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private Task CopyInGameLink() => CopyAsync(SystemLinks.InGame(System!));

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private Task OpenDotlan() => OpenAsync(SystemLinks.Dotlan(System!, _maps.Data[System!.Region]));

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private Task OpenZKillboard() => OpenAsync(SystemLinks.ZKillboard(System!.Id));

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private void ShowOnMap() => _navigation.ShowSystem(System!.Id);

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private void ShowInUniverse() => _navigation.ShowInUniverse(System!.Id);

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private void ShowConstellation() => _navigation.ShowConstellation(System!.Constellation);

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private void ShowRegion() => _navigation.ShowRegion(System!.Region);

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private void ToggleBookmark()
    {
        if (_settings.Find(System!.Id) is null)
        {
            _settings.Put(new Bookmark(System.Id.Value));
        }
        else
        {
            _settings.Remove(System.Id);
        }
    }

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private void SetDestination() => _travel.Routes.SetDestination(System!.Id);

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private void AddWaypoint() => _travel.Routes.AddStop(System!.Id);

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private void SetDestinationAll() => _travel.Routes.SetDestination(System!.Id, all: true);

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private void AddWaypointAll() => _travel.Routes.AddStop(System!.Id, all: true);

    /// <summary>Shows the list of characters in the route panel, to send the selected system to some of them.</summary>
    [RelayCommand(CanExecute = nameof(HasSystem))]
    private void ChooseCharacters()
    {
        _travel.Recipients.IsOpen = true;
        _navigation.ShowPanel(RouteViewModel.PanelId);
    }

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private void StartRoute() => _travel.Routes.StartAt(System!.Id);

    [RelayCommand]
    private void ClearRoute() => _travel.Routes.Clear();

    [RelayCommand]
    private void ClearRouteAll() => _travel.Routes.Clear(all: true);

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private void Avoid() => Avoid(System!.Id.Value);

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private void AvoidConstellation() => Avoid(System!.Constellation.Value);

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private void AvoidRegion() => Avoid(System!.Region.Value);

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private void ToggleReach() => _travel.Jumps.ShowFrom(System!.Id, !_travel.Jumps.Origins.Contains(System.Id));

    [RelayCommand(CanExecute = nameof(CanJump))]
    private void AddJumpStop()
    {
        _travel.Jumps.AddStop(System!.Id);
        _navigation.ShowPanel(JumpsViewModel.PanelId);
    }

    /// <param name="name">What to call it if it cannot be copied. Null for the text itself.</param>
    public async Task CopyAsync(string text, string? name = null)
    {
        if (!await _services.CopyAsync(text))
        {
            _notify(Strings.Format(Strings.NotCopied, name ?? text));
        }
    }

    public void Dispose()
    {
        _navigation.SelectionChanged -= OnSelectionChanged;
        _settings.Changed -= OnSettingsChanged;
        _travel.Jumps.Changed -= OnJumpsChanged;
        _live.CharactersChanged -= TellWho;
    }

    private void TellWho()
    {
        OnPropertyChanged(nameof(DestinationText));
        OnPropertyChanged(nameof(WaypointText));
        OnPropertyChanged(nameof(ClearText));
        OnPropertyChanged(nameof(HasSeveral));
    }

    private string For(string all, string one) => HasSeveral && _live.ActiveCharacter is { } character ? Strings.Format(one, character.Name) : all;

    private void OnJumpsChanged()
    {
        OnPropertyChanged(nameof(ReachText));
        OnPropertyChanged(nameof(ShowsReach));
        AddJumpStopCommand.NotifyCanExecuteChanged();
    }

    private void OnSettingsChanged(AppSettings before)
    {
        OnPropertyChanged(nameof(BookmarkText));
        TellTravel();
    }

    private void TellTravel()
    {
        OnPropertyChanged(nameof(AvoidText));
        OnPropertyChanged(nameof(AvoidConstellationText));
        OnPropertyChanged(nameof(AvoidRegionText));
        OnPropertyChanged(nameof(ReachText));
        OnPropertyChanged(nameof(AvoidsSystem));
        OnPropertyChanged(nameof(AvoidsConstellation));
        OnPropertyChanged(nameof(AvoidsRegion));
        OnPropertyChanged(nameof(ShowsReach));
    }

    private void OnSelectionChanged()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(BookmarkText));
        TellTravel();
        foreach (var command in new IRelayCommand[] { CopyNameCommand, CopyInGameLinkCommand, OpenDotlanCommand, OpenZKillboardCommand, ShowOnMapCommand, ShowInUniverseCommand, ShowConstellationCommand, ShowRegionCommand, ToggleBookmarkCommand,
            SetDestinationCommand, AddWaypointCommand, SetDestinationAllCommand, AddWaypointAllCommand, ChooseCharactersCommand, StartRouteCommand, AvoidCommand, AvoidConstellationCommand, AvoidRegionCommand, ToggleReachCommand, AddJumpStopCommand })
        {
            command.NotifyCanExecuteChanged();
        }
    }

    private void Avoid(int id) => _travel.Routes.Avoid(id, !_travel.Routes.IsAvoided(id));

    private bool IsAvoided(int? id) => id is { } known && _travel.Routes.IsAvoided(known);

    private string TextOf(int? id, string name) => Strings.Format(IsAvoided(id) ? Strings.AvoidNoLonger : Strings.AvoidNamed, name);

    private async Task OpenAsync(Uri page)
    {
        if (!await _services.OpenAsync(page))
        {
            _notify(Strings.Format(Strings.PageNotOpened, page));
        }
    }
}

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Details;
using SMTx.App.Live;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Travel;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Map;

namespace SMTx.App.Maps;

/// <summary>
/// What a player can do with the selected system. The right-click menu and the details panel offer the same actions, so that
/// nothing requires a right mouse button.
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
        live.CharactersChanged += NotifyCharacterChanged;
    }

    /// <summary>The name of the selected system. Empty if there is none.</summary>
    public string Name => System?.Name.In(_maps.Language) ?? "";

    public string Security => System?.Security.ToShortText() ?? "";

    public SKColor SecurityColour => System is { } system ? MapTheme.Of(system.Security, _settings.Current.MapOptions) : default;

    public SKColor SecurityTextColour => MapTheme.TextOn(SecurityColour);

    /// <summary>The system's security class, constellation and region.</summary>
    public string Place => System is { } system ? $"{WorldText.Of(system.Security.Class)} · {_maps.Data[system.Constellation].Name.In(_maps.Language)} · {_maps.Data[system.Region].Name.In(_maps.Language)}" : "";

    /// <summary>
    /// The character that single-character commands apply to, if there are several, and their distance in jumps, if known. Null if there is neither.
    /// </summary>
    public string? Traveller
    {
        get
        {
            string? jumps = System is { } system && _live.JumpsBetween(_live.ActiveCharacter?.System, system.Id) is { } count ? Strings.Format(Strings.JumpsShort, count) : null;
            string? name = HasSeveral ? _live.ActiveCharacter?.Name : null;
            return name is null ? jumps : jumps is null ? name : $"{name} · {jumps}";
        }
    }

    /// <summary>What <see cref="ToggleBookmarkCommand"/> would do.</summary>
    public string BookmarkText => System is { } system && _settings.Find(system.Id) is not null ? Strings.RemoveBookmark : Strings.AddBookmark;

    /// <summary>What <see cref="SetDestinationCommand"/> would do. If there are several characters, it names the one it applies to.</summary>
    public string DestinationText => For(Strings.SetDestination, Strings.SetDestinationFor);

    public string WaypointText => For(Strings.AddWaypoint, Strings.AddWaypointFor);

    /// <summary>Whether there are several characters to choose from.</summary>
    public bool HasSeveral => _live.Characters.Length > 1;

    public string ClearText => For(Strings.ClearRoute, Strings.ClearRouteFor);

    /// <summary>What <see cref="AvoidCommand"/> would do.</summary>
    public string AvoidText => TextOf(System?.Id.Value, Name);

    public string AvoidConstellationText => TextOf(System?.Constellation.Value, System is { } system ? _maps.Data[system.Constellation].Name.In(_maps.Language) : "");

    public string AvoidRegionText => TextOf(System?.Region.Value, System is { } system ? _maps.Data[system.Region].Name.In(_maps.Language) : "");

    /// <summary>What <see cref="ToggleReachCommand"/> would do.</summary>
    public string ReachText => ShowsReach ? Strings.JumpHideFrom : Strings.JumpShowFrom;

    // Whether the effects of these commands are currently on. They stay on until the player turns them off.
    public bool AvoidsSystem => IsAvoided(System?.Id.Value);

    public bool AvoidsConstellation => IsAvoided(System?.Constellation.Value);

    public bool AvoidsRegion => IsAvoided(System?.Region.Value);

    public bool ShowsReach => System is { } system && _travel.Jumps.Origins.Contains(system.Id);

    // The ship can start anywhere, but it can only jump into systems outside high security.
    private bool CanJumpTo => System is { } system && _travel.Jumps.CanJumpInto(system.Id);

    private bool CanJumpThrough => CanJumpTo && _travel.Jumps.Plan is { } plan && System!.Id != plan.Start && System.Id != plan.End;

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

    /// <summary>Brings the details panel for the selected system to the front.</summary>
    [RelayCommand(CanExecute = nameof(HasSystem))]
    private void ShowDetails() => _navigation.ShowPanel(DetailsViewModel.PanelId);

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

    /// <summary>Shows the list of characters in the route panel, so that the selected system can be sent to some of them.</summary>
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

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private void JumpFromHere()
    {
        _travel.Jumps.SetStart(System!.Id);
        _navigation.ShowPanel(JumpsViewModel.PanelId);
    }

    [RelayCommand(CanExecute = nameof(CanJumpTo))]
    private void JumpToHere()
    {
        _travel.Jumps.SetEnd(System!.Id);
        _navigation.ShowPanel(JumpsViewModel.PanelId);
    }

    /// <summary>Uses the system as the replacement for the midpoint that the player is changing, or adds it to the jump route.</summary>
    [RelayCommand(CanExecute = nameof(CanJumpThrough))]
    private void JumpThroughHere()
    {
        _travel.Jumps.Through(System!.Id);
        _navigation.ShowPanel(JumpsViewModel.PanelId);
    }

    /// <param name="name">What to call the text if it cannot be copied. Null to show the text itself.</param>
    public async Task<bool> CopyAsync(string text, string? name = null)
    {
        bool copied = await _services.CopyAsync(text);
        if (!copied)
        {
            _notify(Strings.Format(Strings.NotCopied, name ?? text));
        }

        return copied;
    }

    public void Dispose()
    {
        _navigation.SelectionChanged -= OnSelectionChanged;
        _settings.Changed -= OnSettingsChanged;
        _travel.Jumps.Changed -= OnJumpsChanged;
        _live.CharactersChanged -= NotifyCharacterChanged;
    }

    private void NotifyCharacterChanged()
    {
        OnPropertyChanged(nameof(DestinationText));
        OnPropertyChanged(nameof(WaypointText));
        OnPropertyChanged(nameof(ClearText));
        OnPropertyChanged(nameof(HasSeveral));
        OnPropertyChanged(nameof(Traveller));
    }

    private void NotifySecurityChanged()
    {
        OnPropertyChanged(nameof(Security));
        OnPropertyChanged(nameof(SecurityColour));
        OnPropertyChanged(nameof(SecurityTextColour));
    }

    private string For(string all, string one) => HasSeveral && _live.ActiveCharacter is { } character ? Strings.Format(one, character.Name) : all;

    private void OnJumpsChanged()
    {
        OnPropertyChanged(nameof(ReachText));
        OnPropertyChanged(nameof(ShowsReach));
        JumpThroughHereCommand.NotifyCanExecuteChanged();
    }

    private void OnSettingsChanged(AppSettings before)
    {
        OnPropertyChanged(nameof(BookmarkText));
        NotifySecurityChanged();
        NotifyTravelChanged();
    }

    private void NotifyTravelChanged()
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
        OnPropertyChanged(nameof(Place));
        OnPropertyChanged(nameof(Traveller));
        OnPropertyChanged(nameof(BookmarkText));
        NotifySecurityChanged();
        NotifyTravelChanged();
        foreach (var command in new IRelayCommand[] { CopyNameCommand, CopyInGameLinkCommand, OpenDotlanCommand, OpenZKillboardCommand, ShowOnMapCommand, ShowInUniverseCommand, ShowConstellationCommand, ShowRegionCommand, ShowDetailsCommand, ToggleBookmarkCommand,
            SetDestinationCommand, AddWaypointCommand, SetDestinationAllCommand, AddWaypointAllCommand, ChooseCharactersCommand, StartRouteCommand, AvoidCommand, AvoidConstellationCommand, AvoidRegionCommand, ToggleReachCommand, JumpFromHereCommand, JumpToHereCommand, JumpThroughHereCommand })
        {
            command.NotifyCanExecuteChanged();
        }
    }

    private void Avoid(int id) => _travel.Routes.Avoid(id, !_travel.Routes.IsAvoided(id));

    private bool IsAvoided(int? id) => id is { } known && _travel.Routes.IsAvoided(known);

    private string TextOf(int? id, string name) => Strings.Format(IsAvoided(id) ? Strings.AvoidNoLonger : Strings.AvoidNamed, name);

    /// <summary>Opens a page in the browser, or shows the player its address if that fails.</summary>
    internal async Task OpenAsync(Uri page)
    {
        if (!await _services.OpenAsync(page))
        {
            _notify(Strings.Format(Strings.PageNotOpened, page));
        }
    }
}

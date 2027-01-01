using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Alerts;
using SMTx.App.Live;
using SMTx.App.Panels;
using SMTx.App.Options;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Sharing;
using SMTx.App.World;
using SMTx.Core.Factions;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Map;

namespace SMTx.App.Maps;

/// <summary>A sign or colour of the map with its meaning.</summary>
public sealed record LegendItem(string Name, IReadOnlyList<MarkerPicture> Icons);

/// <summary>A subject and a ground that the player saved.</summary>
public sealed record OwnLens(string Name, IRelayCommand Show, IRelayCommand Remove);

/// <summary>One map panel: its layout and where it looks. What is selected is shared with the rest of the app.</summary>
public sealed partial class MapViewModel : PanelViewModel
{
    private const float ZoomStep = 1.6f;
    private static readonly TimeSpan BetweenLooks = TimeSpan.FromSeconds(30);
    private readonly MapWorkspace _maps;
    private readonly WorldData _world;
    private readonly SettingsService _settings;
    private readonly Navigation _navigation;
    private readonly Situation _situation;
    private readonly Lenses _lenses;
    private DateTimeOffset _looked;

    public MapViewModel(string id, MapWorkspace maps, LiveData live, WorldData world, Situation situation, SystemActions actions, SettingsService settings, Navigation navigation, bool canFollow)
        : base(id)
    {
        (_maps, _world, _settings, _navigation, _situation, _lenses) = (maps, world, settings, navigation, situation, new Lenses(maps, world, situation, settings));
        Actions = actions;
        CanFollow = canFollow;
        Navigator = maps.Map(id);
        LensChoices = world.IsWebPage ? [.. Lenses.Kinds.Where(kind => kind.Value != LensKind.Insurgency)] : Lenses.Kinds;
        Owners = new OwnerKey(Navigator, _lenses, maps, world, situation);
        RegionChoices =
        [
            new(default, Strings.WholeMap),
            new(Warzone.AmarrMinmatar, Strings.Frontlines),
            .. maps.Data.Regions.Where(region => !region.Hidden).Select(region => new Choice<MapPart>(region.Id, region.Name.In(maps.Language))).OrderBy(choice => choice.Name, StringComparer.Create(Strings.Culture, ignoreCase: true)),
        ];
        maps.RegionChanged += OnRegionChanged;
        maps.ThemeChanged += OnThemeChanged;
        world.Changed += OnWorldChanged;
        situation.KillsChanged += OnKillsChanged;
        situation.RewindChanged += Refresh;
        situation.StandingsChanged += Refresh;
        live.Ticked += OnTicked;
        settings.Changed += OnSettingsChanged;
        maps.OwnerPicked += OnOwnerPicked;
        maps.OwnerHighlighted += OnOwnerHighlighted;
        maps.LooksReplaced += ShowLook;
        Navigator.FollowingChanged += OnFollowingChanged;
        Navigator.Changed += Owners.Follow;
        OnDispose(() =>
        {
            maps.ThemeChanged -= OnThemeChanged;
            world.Changed -= OnWorldChanged;
            situation.KillsChanged -= OnKillsChanged;
            situation.RewindChanged -= Refresh;
            situation.StandingsChanged -= Refresh;
            live.Ticked -= OnTicked;
            settings.Changed -= OnSettingsChanged;
            maps.OwnerPicked -= OnOwnerPicked;
            maps.OwnerHighlighted -= OnOwnerHighlighted;
            maps.LooksReplaced -= ShowLook;
            maps.RegionChanged -= OnRegionChanged;
            Navigator.FollowingChanged -= OnFollowingChanged;
            Navigator.Changed -= Owners.Follow;
        });

        Refresh();

        void OnWorldChanged(WorldParts parts)
        {
            if ((parts & (_lenses.Needs(Look) | WorldParts.Names)) != 0)
            {
                Refresh();
            }
        }

        void OnKillsChanged()
        {
            if (Look.Lens == LensKind.Intel)
            {
                RenewLease();
                Refresh();
            }
        }

        // Timers run out without any news.
        void OnTicked()
        {
            if (world.Now - _looked >= BetweenLooks)
            {
                Refresh();
            }
        }

        void OnSettingsChanged(AppSettings before)
        {
            if (before.Lenses != settings.Current.Lenses)
            {
                OnPropertyChanged(nameof(OwnLenses));
            }

            if (before.ShowsOwnerKey != settings.Current.ShowsOwnerKey)
            {
                OnPropertyChanged(nameof(IsKeyOpen));
            }

            if (before.Sovereignty?.HidesNpcOwners != settings.Current.Sovereignty?.HidesNpcOwners)
            {
                Refresh();
            }

            if (before.Markers != settings.Current.Markers || before.Live != settings.Current.Live)
            {
                OnPropertyChanged(nameof(Legend));
            }
        }

        void OnOwnerPicked()
        {
            if (maps.PickedOwner is not null && IsActive && !Look.ShowsOwners)
            {
                Look = Look with { Ground = GroundKind.Owner };
            }

            Refresh();
        }

        void OnOwnerHighlighted(bool show)
        {
            if (show && IsActive && !Look.ShowsOwners)
            {
                Look = Look with { Ground = GroundKind.Owner };
            }

            Refresh();
        }

        void OnRegionChanged(MapNavigator map)
        {
            if (map == Navigator)
            {
                foreach (string name in new[] { nameof(OnlyRegion), nameof(IsWhole), nameof(TabName), nameof(ShowAllText), nameof(IsSchematic), nameof(IsGeographic), nameof(IsFrontlines), nameof(IsMinmatarWar), nameof(IsCaldariWar), nameof(WarControl) })
                {
                    OnPropertyChanged(name);
                }
            }
        }

        void OnFollowingChanged() => OnPropertyChanged(nameof(IsFollowing));
        void OnThemeChanged()
        {
            OnPropertyChanged(nameof(Theme));
            OnPropertyChanged(nameof(Legend));
        }
    }

    public static PanelInfo Info(MapWorkspace maps, LiveData live, WorldData world, Situation situation, SystemActions actions, SettingsService settings, Navigation navigation, bool canFollow) => new(
        MapWorkspace.PanelId, () => Strings.PanelMap, Icons.Map, id => new MapViewModel(id, maps, live, world, situation, actions, settings, navigation, canFollow), IsMain: true, CanHaveSeveral: true);

    public MapNavigator Navigator { get; }

    /// <summary>What can be done with the selected system. The right-click menu shows these.</summary>
    public SystemActions Actions { get; }

    public MapTheme Theme => _maps.Theme;

    public bool IsSchematic
    {
        get => Navigator.LayoutKind == LayoutKind.Schematic;
        set => SwitchTo(value ? LayoutKind.Schematic : LayoutKind.Geographic);
    }

    public bool IsGeographic
    {
        get => !IsSchematic;
        set => IsSchematic = !value;
    }

    /// <summary>The two wars, by their names in the player's language.</summary>
    public static IReadOnlyList<Choice<Warzone>> Warzones => [new(Warzone.AmarrMinmatar, Strings.WarzoneMinmatar), new(Warzone.CaldariGallente, Strings.WarzoneCaldari)];

    /// <summary>The whole map, the frontlines, and every region by its name.</summary>
    public IReadOnlyList<Choice<MapPart>> RegionChoices { get; }

    /// <summary>The only region that this map shows, with the systems beyond its gates beside them. The frontlines are one choice for both wars.</summary>
    public Choice<MapPart> OnlyRegion
    {
        get => RegionChoices.FirstOrDefault(choice => IsFrontlines ? choice.Value.Warzone is not null : choice.Value == Navigator.Scene.Part) ?? RegionChoices[0];
        set
        {
            if (value is not null && !(IsFrontlines && value.Value.Warzone is not null))
            {
                _maps.ShowOnly(Id, value.Value);
            }
        }
    }

    public bool IsWhole => Navigator.Scene.Part.IsWhole;

    /// <summary>It shows one of the two warzones, as EVE's website does.</summary>
    public bool IsFrontlines => Navigator.Scene.Warzone is not null;

    // For the two buttons. One that goes up says nothing: the one that goes down does.
    public bool IsMinmatarWar
    {
        get => Navigator.Scene.Part.Warzone == Warzone.AmarrMinmatar;
        set => ShowWar(value, Warzone.AmarrMinmatar);
    }

    public bool IsCaldariWar
    {
        get => Navigator.Scene.Part.Warzone == Warzone.CaldariGallente;
        set => ShowWar(value, Warzone.CaldariGallente);
    }

    private void ShowWar(bool show, Warzone zone)
    {
        if (show && IsFrontlines)
        {
            _maps.ShowOnly(Id, zone);
        }
    }

    /// <summary>How many systems of the warzone each side holds. Null for other maps, and until that is known.</summary>
    public string? WarControl => Navigator.Scene.Warzone is { } zone && _world.War is { } war
        ? string.Join(" · ", zone.Places.Where(place => place.IsInside).Select(place => war.Systems.GetValueOrDefault(place.System)).OfType<WarSystem>()
            .GroupBy(system => system.Occupier).OrderByDescending(side => side.Count()).ThenBy(side => side.Key.Value).Select(side => $"{_maps.Name(side.Key)}: {side.Count()}")) is { Length: > 0 } text ? text : null
        : null;

    /// <summary>The region or war it shows, or New Eden for the whole map.</summary>
    public override string TabName => IsWhole ? Strings.NewEden : Navigator.Scene.Part.Warzone is { } zone ? Warzones.First(choice => choice.Value == zone).Name : OnlyRegion.Name;

    public string ShowAllText => IsWhole ? Strings.ShowAll : IsFrontlines ? Strings.ShowWarzone : Strings.ShowRegion;

    /// <summary>How maps are drawn, everywhere.</summary>
    [RelayCommand]
    private void OpenOptions() => _navigation.ShowOptions("map");

    /// <summary>What this workspace shows on its maps.</summary>
    [RelayCommand]
    private void OpenLayers() => _navigation.ShowOptions("workspaces");

    /// <summary>Goes on to the region of a system beyond the region or warzone that is shown. Does nothing with any other system.</summary>
    /// <param name="system">Its place in the scene, or -1.</param>
    public void GoBeyond(int system)
    {
        if (system >= 0 && Navigator.Scene.IsBeyond(system))
        {
            var beyond = Navigator.Scene.Systems[system];
            _maps.ShowOnly(Id, beyond.Region);
            Navigator.Select(beyond.Id);
        }
    }

    public IReadOnlyList<Choice<LensKind>> LensChoices { get; }

    public IReadOnlyList<Choice<GroundKind>> GroundChoices { get; } = Grounds;

    /// <summary>Everything that can be under the systems, by its name in the player's language.</summary>
    public static IReadOnlyList<Choice<GroundKind>> Grounds =>
    [
        new(GroundKind.None, Strings.GroundNone), new(GroundKind.Owner, Strings.GroundOwner), new(GroundKind.Standings, Strings.GroundStandings), new(GroundKind.Timers, Strings.GroundTimers),
        new(GroundKind.Incursions, Strings.GroundIncursions), new(GroundKind.NpcChange, Strings.GroundNpcChange), new(GroundKind.Occupier, Strings.GroundOccupier), new(GroundKind.Storms, Strings.Storms),
    ];

    /// <summary>What the value on each system is about.</summary>
    public Choice<LensKind> Lens
    {
        get => LensChoices.FirstOrDefault(choice => choice.Value == Look.Lens) ?? LensChoices[0];
        set => Look = value is null ? Look : Look with { Lens = value.Value };
    }

    /// <summary>What the ground under the systems says.</summary>
    public Choice<GroundKind> Ground
    {
        get => GroundChoices.FirstOrDefault(choice => choice.Value == Look.Ground) ?? GroundChoices[0];
        set => Look = value is null ? Look : Look with { Ground = value.Value };
    }

    /// <summary>What the player saved, for all maps.</summary>
    public IReadOnlyList<OwnLens> OwnLenses =>
    [
        .. (_settings.Current.Lenses ?? []).Select(lens => new OwnLens(
            lens.Name, new RelayCommand(() => Show(lens)), new RelayCommand(() => _settings.Change(s => s with { Lenses = [.. (s.Lenses ?? []).Where(other => other != lens)] })))),
    ];

    /// <summary>The name for the lens that is saved next.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveLensCommand))]
    public partial string OwnName { get; set; } = "";

    private bool HasOwnName => !string.IsNullOrWhiteSpace(OwnName);

    public void Show(SavedLens lens) => Look = new(lens.Lens, lens.Ground);

    /// <summary>Saves what this map shows. The same name again replaces it.</summary>
    [RelayCommand(CanExecute = nameof(HasOwnName))]
    private void SaveLens()
    {
        _settings.Change(s => s.WithLenses([new(OwnName.Trim(), Look.Lens, Look.Ground)]));
        OwnName = "";
    }

    /// <summary>What the values and the colours of the ground mean.</summary>
    public string LensHint => Look.Lens switch
    {
        LensKind.Intel => Strings.LensIntelHint,
        LensKind.Ratting => Strings.LensRattingHint,
        LensKind.Travel => Strings.LensTravelHint,
        LensKind.Sovereignty => Strings.LensSovereigntyHint,
        LensKind.War => Strings.LensWarHint,
        LensKind.Insurgency => Strings.LensInsurgencyHint,
        LensKind.Upgrades => Strings.LensUpgradesHint,
        LensKind.Standings => Strings.GroundStandingsHint,
        LensKind.Owner => Strings.GroundOwnerHint,
        _ => Strings.LensSecurityHint,
    };

    public string GroundHint => Look.Ground switch
    {
        GroundKind.Owner => Strings.GroundOwnerHint,
        GroundKind.Standings => Strings.GroundStandingsHint,
        GroundKind.Timers => Strings.GroundTimersHint,
        GroundKind.Incursions => Strings.GroundIncursionsHint,
        GroundKind.NpcChange => Strings.GroundNpcChangeHint,
        GroundKind.Occupier => Strings.GroundOccupierHint,
        GroundKind.Storms => Strings.GroundStormsHint,
        _ => Strings.GroundNoneHint,
    };

    /// <summary>The one owner that the map is about, if the player picked one.</summary>
    public string? PickedOwner => Look.ShowsOwners && _maps.PickedOwner is { } owner
        ? Strings.Format(Strings.OnlyOwner, _maps.Data.Find(new FactionId((int)owner)) is not null ? _maps.NpcName(new((int)owner)) : _world.NameOf(owner) ?? Strings.UnknownName) : null;

    /// <summary>What the active character thinks of that owner. Null without a standing.</summary>
    public NameMark? PickedOwnerMark => PickedOwner is not null && _maps.PickedOwner is { } owner && _maps.Data.Find(new FactionId((int)owner)) is null
        ? NameMark.Of(_situation, new AllianceId(owner), _world.NameOf(owner)) : null;

    /// <summary>Whose the colours in view are. Empty unless the values or the ground are about owners.</summary>
    public OwnerKey Owners { get; }

    /// <summary>Closed, only its heading is left. The same for all maps.</summary>
    public bool IsKeyOpen
    {
        get => _settings.Current.ShowsOwnerKey;
        set => _settings.Change(settings => settings with { ShowsOwnerKey = value });
    }

    [RelayCommand]
    private void ShowAllOwners() => _maps.PickOwner(null);

    /// <summary>What the signs and colours on the map mean: the markers that are on, and the lines and live marks.</summary>
    public IReadOnlyList<LegendItem> Legend =>
    [
        .. MarkerChoice.All(_settings).Concat(MarkerChoice.OfCharacters(_settings)).Where(marker => marker.IsOn).Select(marker => new LegendItem(marker.Name, marker.Icons)),
        .. ThemeColours.All.Where(colour => InLegend.Contains(colour.Key)).Select(colour => new LegendItem(colour.Name(), [new(Swatch, colour.Get(Theme))])),
    ];

    private const string Swatch = "M2 2 H22 V22 H2 Z";

    private static readonly string[] InLegend = ["gate", "constellationGate", "regionGate", "hostile", "clear", "character", "fleet", "kill", "route", "bridge", "wormhole", "reach", "dangerZone"];

    /// <summary>Whose standings the values or the ground show. Null if neither does, or if there is only one character.</summary>
    public string? Whose => (Look.Lens == LensKind.Standings || Look.Ground == GroundKind.Standings) && Problem is null ? WorldText.Whose(_situation) : null;

    /// <summary>Why something that was chosen is not there. Null if everything is.</summary>
    public string? Problem => _lenses.Problem(Look);

    private MapLook Look
    {
        get => _maps.LookOf(Id);
        set
        {
            if (value != Look)
            {
                _maps.SetLook(Id, value);
                ShowLook();
            }
        }
    }

    private void ShowLook()
    {
        RenewLease();
        Refresh();
        foreach (string name in new[] { nameof(Lens), nameof(Ground), nameof(LensHint), nameof(GroundHint) })
        {
            OnPropertyChanged(name);
        }
    }

    /// <summary>The map moves along with the active character.</summary>
    public bool IsFollowing
    {
        get => Navigator.IsFollowing;
        set => Navigator.IsFollowing = value;
    }

    /// <summary>Only where the app can know where a character is.</summary>
    public bool CanFollow { get; }

    /// <summary>The player used this map last.</summary>
    public bool IsActive => _maps.Active == Id;

    /// <summary>Tells the app that this is the map the player is using.</summary>
    public void Activate() => _maps.Activate(Id);

    [RelayCommand]
    private void ZoomIn() => Navigator.ZoomBy(ZoomStep, Middle);

    [RelayCommand]
    private void ZoomOut() => Navigator.ZoomBy(1 / ZoomStep, Middle);

    [RelayCommand]
    private void ShowAll() => Navigator.ShowAll();

    protected override IDisposable? Lease() => _world.Use(_lenses.Needs(Look) | Lenses.Adds(Look));

    protected override void OnShown() => Refresh();

    protected override void OnHidden() => Owners.Clear();

    private void Refresh()
    {
        _looked = _world.Now;
        Navigator.Lens = _lenses.Make(Look, Navigator.Lens);
        OnPropertyChanged(nameof(Problem));
        OnPropertyChanged(nameof(Whose));
        OnPropertyChanged(nameof(PickedOwner));
        OnPropertyChanged(nameof(PickedOwnerMark));
        OnPropertyChanged(nameof(WarControl));
        if (IsShown && Look.ShowsOwners)
        {
            Owners.Refresh();
        }
        else
        {
            Owners.Clear();
        }
    }

    private SKPoint Middle => new(Navigator.View.Width / 2, Navigator.View.Height / 2);

    private void SwitchTo(LayoutKind kind)
    {
        Navigator.SwitchTo(kind);
        OnPropertyChanged(nameof(IsSchematic));
        OnPropertyChanged(nameof(IsGeographic));
    }
}

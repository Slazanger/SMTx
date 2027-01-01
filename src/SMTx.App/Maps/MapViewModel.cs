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
using SMTx.App.Workspaces;
using SMTx.App.World;
using SMTx.Core.Factions;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Map;

namespace SMTx.App.Maps;

/// <summary>A marker or colour on the map, with its meaning.</summary>
public sealed record LegendItem(string Name, IReadOnlyList<MarkerPicture> Icons);

/// <summary>A view: a value and a background that the player saved.</summary>
public sealed record OwnView(string Name, IRelayCommand Show, IRelayCommand Remove);

/// <summary>One map panel: its layout and camera position. The selection is shared with the rest of the app.</summary>
public sealed partial class MapViewModel : PanelViewModel
{
    private const float ZoomStep = 1.6f;
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(30);
    private readonly MapWorkspace _maps;
    private readonly WorldData _world;
    private readonly SettingsService _settings;
    private readonly Navigation _navigation;
    private readonly LiveSituation _situation;
    private readonly ValueCalculator _calculator;
    private DateTimeOffset _looked;

    public MapViewModel(string id, MapWorkspace maps, LiveData live, WorldData world, LiveSituation situation, SystemActions actions, SettingsService settings, Navigation navigation, bool canFollow)
        : base(id)
    {
        (_maps, _world, _settings, _navigation, _situation, _calculator) = (maps, world, settings, navigation, situation, new ValueCalculator(maps, world, situation, settings));
        Actions = actions;
        CanFollow = canFollow;
        Navigator = maps.Map(id);
        ValueChoices = world.IsWebPage ? [.. ValueCalculator.Kinds.Where(kind => kind.Value != ValueKind.Insurgency)] : ValueCalculator.Kinds;
        Owners = new OwnerKey(Navigator, _calculator, maps, world, situation);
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
            if ((parts & (_calculator.Needs(Look) | WorldParts.Names)) != 0)
            {
                Refresh();
            }
        }

        void OnKillsChanged()
        {
            if (Look.Value == ValueKind.Intel)
            {
                RenewLease();
                Refresh();
            }
        }

        // Timers run out even when no new data arrives.
        void OnTicked()
        {
            if (world.Now - _looked >= CheckInterval)
            {
                Refresh();
            }
        }

        void OnSettingsChanged(AppSettings before)
        {
            if (before.Views != settings.Current.Views)
            {
                OnPropertyChanged(nameof(OwnViews));
            }

            if (before.ShowsOwnerKey != settings.Current.ShowsOwnerKey)
            {
                OnPropertyChanged(nameof(IsKeyOpen));
            }

            if (before.Sovereignty.HidesNpcOwners != settings.Current.Sovereignty.HidesNpcOwners)
            {
                Refresh();
            }

            if (before.Layers != settings.Current.Layers || before.Live != settings.Current.Live)
            {
                OnPropertyChanged(nameof(Legend));
            }
        }

        void OnOwnerPicked()
        {
            if (maps.PickedOwner is not null && IsActive && !Look.ShowsOwners)
            {
                Look = Look with { Background = BackgroundKind.Owner };
            }

            Refresh();
        }

        void OnOwnerHighlighted(bool show)
        {
            if (show && IsActive && !Look.ShowsOwners)
            {
                Look = Look with { Background = BackgroundKind.Owner };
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

    public static PanelInfo Info(AppServices app, SystemActions actions, bool canFollow) => new(
        MapWorkspace.PanelId, () => Strings.PanelMap, Icons.Map, id => new MapViewModel(id, app.Maps, app.Live, app.World, app.Situation, actions, app.Settings, app.Navigation, canFollow), IsMain: true, CanHaveSeveral: true);

    public MapNavigator Navigator { get; }

    /// <summary>The actions for the selected system, as shown in the right-click menu.</summary>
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

    /// <summary>The two warzones, with their names in the player's language.</summary>
    public static IReadOnlyList<Choice<Warzone>> Warzones => [new(Warzone.AmarrMinmatar, Strings.WarzoneMinmatar), new(Warzone.CaldariGallente, Strings.WarzoneCaldari)];

    /// <summary>The whole map, the Frontlines, and every region by name.</summary>
    public IReadOnlyList<Choice<MapPart>> RegionChoices { get; }

    /// <summary>The only region that this map shows, along with the systems just beyond its gates. The Frontlines are a single choice for both warzones.</summary>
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

    /// <summary>Whether the map shows one of the two warzones, as EVE's website does.</summary>
    public bool IsFrontlines => Navigator.Scene.Warzone is not null;

    // For the two toggle buttons. The button that is released does nothing; the one that is pressed switches the map.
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

    /// <summary>How many of the warzone's systems each side holds. Null for other maps, and until the numbers are known.</summary>
    public string? WarControl => Navigator.Scene.Warzone is { } zone && _world.War is { } war
        ? string.Join(" · ", zone.Places.Where(place => place.IsInside).Select(place => war.Systems.GetValueOrDefault(place.System)).OfType<WarSystem>()
            .GroupBy(system => system.Occupier).OrderByDescending(side => side.Count()).ThenBy(side => side.Key.Value).Select(side => $"{_maps.Name(side.Key)}: {side.Count()}")) is { Length: > 0 } text ? text : null
        : null;

    /// <summary>The region or warzone that the map shows, or New Eden for the whole map.</summary>
    public override string TabName => IsWhole ? Strings.NewEden : Navigator.Scene.Part.Warzone is { } zone ? Warzones.First(choice => choice.Value == zone).Name : OnlyRegion.Name;

    public string ShowAllText => IsWhole ? Strings.ShowAll : IsFrontlines ? Strings.ShowWarzone : Strings.ShowRegion;

    /// <summary>Opens the options for how all maps are drawn.</summary>
    [RelayCommand]
    private void OpenOptions() => _navigation.ShowOptions(MapOptionsViewModel.PanelId);

    /// <summary>Opens the options for what this workspace shows on its maps.</summary>
    [RelayCommand]
    private void OpenLayers() => _navigation.ShowOptions(WorkspaceOptionsViewModel.PanelId);

    /// <summary>Moves on to the region of a system that lies beyond the region or warzone shown. Does nothing for any other system.</summary>
    /// <param name="system">Its index in the scene, or -1.</param>
    public void OpenNeighbour(int system)
    {
        if (system >= 0 && Navigator.Scene.IsOutside(system))
        {
            var beyond = Navigator.Scene.Systems[system];
            _maps.ShowOnly(Id, beyond.Region);
            Navigator.Select(beyond.Id);
        }
    }

    public IReadOnlyList<Choice<ValueKind>> ValueChoices { get; }

    public IReadOnlyList<Choice<BackgroundKind>> BackgroundChoices { get; } = ValueCalculator.Backgrounds;

    /// <summary>The value shown on each system.</summary>
    public Choice<ValueKind> Value
    {
        get => ValueChoices.FirstOrDefault(choice => choice.Value == Look.Value) ?? ValueChoices[0];
        set => Look = value is null ? Look : Look with { Value = value.Value };
    }

    /// <summary>The background behind the systems.</summary>
    public Choice<BackgroundKind> Background
    {
        get => BackgroundChoices.FirstOrDefault(choice => choice.Value == Look.Background) ?? BackgroundChoices[0];
        set => Look = value is null ? Look : Look with { Background = value.Value };
    }

    /// <summary>The player's saved views, shared by all maps.</summary>
    public IReadOnlyList<OwnView> OwnViews =>
    [
        .. (_settings.Current.Views ?? []).Select(view => new OwnView(
            view.Name, new RelayCommand(() => Show(view)), new RelayCommand(() => _settings.Change(s => s with { Views = [.. (s.Views ?? []).Where(other => other != view)] })))),
    ];

    /// <summary>The name for the next view to be saved.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveViewCommand))]
    public partial string OwnName { get; set; } = "";

    private bool HasOwnName => !string.IsNullOrWhiteSpace(OwnName);

    public void Show(SavedView view) => Look = new(view.Value, view.Background);

    /// <summary>Saves the value and background of this map as a view. Reusing a name replaces the earlier view.</summary>
    [RelayCommand(CanExecute = nameof(HasOwnName))]
    private void SaveView()
    {
        _settings.Change(s => s.WithViews([new(OwnName.Trim(), Look.Value, Look.Background)]));
        OwnName = "";
    }

    /// <summary>Explains the values and the background colours.</summary>
    public string ValueHint => ValueCalculator.HintOf(Look.Value);

    public string BackgroundHint => ValueCalculator.HintOf(Look.Background);

    /// <summary>The only owner whose systems the map colours, if the player picked one.</summary>
    public string? PickedOwner => Look.ShowsOwners && _maps.PickedOwner is { } owner
        ? Strings.Format(Strings.OnlyOwner, _maps.Data.Find(new FactionId((int)owner)) is not null ? _maps.NpcName(new((int)owner)) : _world.NameOf(owner) ?? Strings.UnknownName) : null;

    /// <summary>The active character's standing towards that owner. Null without a standing.</summary>
    public NameMark? PickedOwnerMark => PickedOwner is not null && _maps.PickedOwner is { } owner && _maps.Data.Find(new FactionId((int)owner)) is null
        ? NameMark.Of(_situation, new AllianceId(owner), _world.NameOf(owner)) : null;

    /// <summary>The owners of the colours in view. Empty unless the values or the background show owners.</summary>
    public OwnerKey Owners { get; }

    /// <summary>Whether the key is open. When closed, only its heading is shown. Shared by all maps.</summary>
    public bool IsKeyOpen
    {
        get => _settings.Current.ShowsOwnerKey;
        set => _settings.Change(settings => settings with { ShowsOwnerKey = value });
    }

    [RelayCommand]
    private void ShowAllOwners() => _maps.PickOwner(null);

    /// <summary>The meaning of the signs and colours on the map: the markers that are turned on, the lines and the live marks.</summary>
    public IReadOnlyList<LegendItem> Legend =>
    [
        .. MarkerChoice.All(_settings).Concat(MarkerChoice.OfCharacters(_settings)).Where(marker => marker.IsOn).Select(marker => new LegendItem(marker.Name, marker.Icons)),
        .. ThemeColours.All.Where(colour => InLegend.Contains(colour.Key)).Select(colour => new LegendItem(colour.Name(), [new(Swatch, colour.Get(Theme))])),
    ];

    private const string Swatch = "M2 2 H22 V22 H2 Z";

    private static readonly string[] InLegend = ["gate", "constellationGate", "regionGate", "hostile", "clear", "character", "fleet", "kill", "route", "bridge", "wormhole", "reach", "dangerZone"];

    /// <summary>The character whose standings the values or the background show. Null if neither shows standings, or if there is only one character.</summary>
    public string? Whose => (Look.Value == ValueKind.Standings || Look.Background == BackgroundKind.Standings) && Problem is null ? WorldText.Whose(_situation) : null;

    /// <summary>Why something the player chose is missing. Null if nothing is.</summary>
    public string? Problem => _calculator.Problem(Look);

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
        foreach (string name in new[] { nameof(Value), nameof(Background), nameof(ValueHint), nameof(BackgroundHint) })
        {
            OnPropertyChanged(name);
        }
    }

    /// <summary>Whether the map moves along with the active character.</summary>
    public bool IsFollowing
    {
        get => Navigator.IsFollowing;
        set => Navigator.IsFollowing = value;
    }

    /// <summary>Only true where the app can know a character's location.</summary>
    public bool CanFollow { get; }

    /// <summary>Whether this is the map that the player used last.</summary>
    public bool IsActive => _maps.Active == Id;

    /// <summary>Tells the app that this is the map the player is using.</summary>
    public void Activate() => _maps.Activate(Id);

    [RelayCommand]
    private void ZoomIn() => Navigator.ZoomBy(ZoomStep, Middle);

    [RelayCommand]
    private void ZoomOut() => Navigator.ZoomBy(1 / ZoomStep, Middle);

    [RelayCommand]
    private void ShowAll() => Navigator.ShowAll();

    protected override IDisposable? Lease() => _world.Use(_calculator.Needs(Look) | ValueCalculator.Adds(Look));

    protected override void OnShown() => Refresh();

    protected override void OnHidden() => Owners.Clear();

    private void Refresh()
    {
        _looked = _world.Now;
        Navigator.MapValues = _calculator.Make(Look, Navigator.MapValues);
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

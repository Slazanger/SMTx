using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Alerts;
using SMTx.App.Live;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Map;

namespace SMTx.App.Maps;

/// <summary>One map panel: its layout and where it looks. What is selected is shared with the rest of the app.</summary>
public sealed partial class MapViewModel : PanelViewModel
{
    private const float ZoomStep = 1.6f;
    private static readonly TimeSpan BetweenLooks = TimeSpan.FromSeconds(30);
    private readonly MapWorkspace _maps;
    private readonly WorldData _world;
    private readonly Lenses _lenses;
    private DateTimeOffset _looked;

    public MapViewModel(string id, MapWorkspace maps, LiveData live, WorldData world, Situation situation, SystemActions actions, bool canFollow)
        : base(id)
    {
        (_maps, _world, _lenses) = (maps, world, new Lenses(maps, world, situation));
        Actions = actions;
        CanFollow = canFollow;
        Navigator = maps.Map(id);
        maps.ThemeChanged += OnThemeChanged;
        world.Changed += OnWorldChanged;
        situation.KillsChanged += OnKillsChanged;
        situation.RewindChanged += Refresh;
        situation.StandingsChanged += Refresh;
        live.Ticked += OnTicked;
        Navigator.FollowingChanged += OnFollowingChanged;
        OnDispose(() =>
        {
            maps.ThemeChanged -= OnThemeChanged;
            world.Changed -= OnWorldChanged;
            situation.KillsChanged -= OnKillsChanged;
            situation.RewindChanged -= Refresh;
            situation.StandingsChanged -= Refresh;
            live.Ticked -= OnTicked;
            Navigator.FollowingChanged -= OnFollowingChanged;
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

        void OnFollowingChanged() => OnPropertyChanged(nameof(IsFollowing));
        void OnThemeChanged() => OnPropertyChanged(nameof(Theme));
    }

    public static PanelInfo Info(MapWorkspace maps, LiveData live, WorldData world, Situation situation, SystemActions actions, bool canFollow) => new(
        MapWorkspace.PanelId, () => Strings.PanelMap, Icons.Map, id => new MapViewModel(id, maps, live, world, situation, actions, canFollow), IsMain: true, CanHaveSeveral: true);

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

    public IReadOnlyList<Choice<LensKind>> LensChoices { get; } =
    [
        new(LensKind.Security, Strings.LensSecurity), new(LensKind.Intel, Strings.LensIntel), new(LensKind.Ratting, Strings.LensRatting), new(LensKind.Travel, Strings.LensTravel),
        new(LensKind.Sovereignty, Strings.LensSovereignty), new(LensKind.War, Strings.LensWar), new(LensKind.Insurgency, Strings.LensInsurgency),
    ];

    public IReadOnlyList<Choice<GroundKind>> GroundChoices { get; } =
    [
        new(GroundKind.None, Strings.GroundNone), new(GroundKind.Owner, Strings.GroundOwner), new(GroundKind.Standings, Strings.GroundStandings), new(GroundKind.Timers, Strings.GroundTimers),
        new(GroundKind.Incursions, Strings.GroundIncursions), new(GroundKind.NpcChange, Strings.GroundNpcChange), new(GroundKind.Occupier, Strings.GroundOccupier),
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

    /// <summary>What the values and the colours of the ground mean.</summary>
    public string LensHint => Look.Lens switch
    {
        LensKind.Intel => Strings.LensIntelHint,
        LensKind.Ratting => Strings.LensRattingHint,
        LensKind.Travel => Strings.LensTravelHint,
        LensKind.Sovereignty => Strings.LensSovereigntyHint,
        LensKind.War => Strings.LensWarHint,
        LensKind.Insurgency => Strings.LensInsurgencyHint,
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
        _ => Strings.GroundNoneHint,
    };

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
                RenewLease();
                Refresh();
                foreach (string name in new[] { nameof(Lens), nameof(Ground), nameof(LensHint), nameof(GroundHint) })
                {
                    OnPropertyChanged(name);
                }
            }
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

    protected override IDisposable? Lease() => _world.Use(_lenses.Needs(Look));

    protected override void OnShown() => Refresh();

    private void Refresh()
    {
        _looked = _world.Now;
        Navigator.Lens = _lenses.Make(Look, Navigator.Lens);
        OnPropertyChanged(nameof(Problem));
    }

    private SKPoint Middle => new(Navigator.View.Width / 2, Navigator.View.Height / 2);

    private void SwitchTo(LayoutKind kind)
    {
        Navigator.SwitchTo(kind);
        OnPropertyChanged(nameof(IsSchematic));
        OnPropertyChanged(nameof(IsGeographic));
    }
}

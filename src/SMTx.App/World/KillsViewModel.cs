using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Alerts;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Kills;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>Which kills the panel lists. Saved, so never rename one.</summary>
public enum KillScope
{
    /// <summary>In the region that the map shows, or everywhere while it shows several.</summary>
    Region,
    Everywhere,
    Jumps5,
    Jumps10,
    Jumps20,
}

/// <summary>The kills of the last while, and the camps and gangs that they give away.</summary>
public sealed partial class KillsViewModel : PanelViewModel
{
    private const int Most = 100;
    private static readonly SKColor Loss = new(0xFFBE7CFF), Pod = new(0xFF7F6A99), Danger = new(0xFFFF4B4B);

    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly Situation _situation;
    private readonly MapWorkspace _maps;
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;
    private readonly ISystemServices _services;
    private RegionId? _region;

    public KillsViewModel(string id, LiveData live, WorldData world, Situation situation, MapWorkspace maps, Navigation navigation, SettingsService settings, ISystemServices services)
        : base(id)
    {
        (_live, _world, _situation, _maps, _navigation, _settings, _services) = (live, world, situation, maps, navigation, settings, services);
        situation.KillsChanged += Refresh;
        world.Changed += OnWorldChanged;
        live.CharactersChanged += Refresh;
        situation.StandingsChanged += Refresh;
        live.Ticked += OnTicked;
        OnDispose(() =>
        {
            situation.KillsChanged -= Refresh;
            world.Changed -= OnWorldChanged;
            live.CharactersChanged -= Refresh;
            situation.StandingsChanged -= Refresh;
            live.Ticked -= OnTicked;
        });

        void OnWorldChanged(WorldParts parts)
        {
            if (parts.HasFlag(WorldParts.Names))
            {
                Refresh();
            }
        }

        void OnTicked()
        {
            if (Settings.Scope == KillScope.Region && RegionInView != _region)
            {
                Refresh();
            }
        }
    }

    public static PanelInfo Info(LiveData live, WorldData world, Situation situation, MapWorkspace maps, Navigation navigation, SettingsService settings, ISystemServices services) => new(
        "kills", () => Strings.PanelKills, Icons.Kills, id => new KillsViewModel(id, live, world, situation, maps, navigation, settings, services));

    /// <summary>Camps and gangs. They are guesses, so they are kept apart from what is known.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasGuesses))]
    public partial IReadOnlyList<Row> Guesses { get; private set; } = [];

    public bool HasGuesses => Guesses.Count > 0;

    [ObservableProperty]
    public partial IReadOnlyList<Row> Items { get; private set; } = [];

    /// <summary>Whose standings these are. Null if there is only one character, or nothing to see.</summary>
    [ObservableProperty]
    public partial string? Whose { get; private set; }

    /// <summary>Why there is nothing to see. Null if there is something.</summary>
    [ObservableProperty]
    public partial string? Empty { get; private set; }

    public IReadOnlyList<Choice<KillScope>> Scopes { get; } =
    [
        new(KillScope.Region, Strings.KillsInRegion), new(KillScope.Everywhere, Strings.KillsEverywhere),
        new(KillScope.Jumps5, Strings.Format(Strings.WithinJumps, 5)), new(KillScope.Jumps10, Strings.Format(Strings.WithinJumps, 10)), new(KillScope.Jumps20, Strings.Format(Strings.WithinJumps, 20)),
    ];

    public Choice<KillScope> Scope
    {
        get => Scopes.FirstOrDefault(choice => choice.Value == Settings.Scope) ?? Scopes[0];
        set
        {
            if (value is not null)
            {
                Change(Settings with { Scope = value.Value });
            }
        }
    }

    public bool IsOn
    {
        get => Settings.Kills;
        set => Change(Settings with { Kills = value });
    }

    public bool ShowPods
    {
        get => Settings.Pods;
        set => Change(Settings with { Pods = value });
    }

    public decimal? Minutes
    {
        get => Settings.KillMinutes;
        set
        {
            if (value is { } minutes)
            {
                Change(Settings with { KillMinutes = (int)Math.Clamp(minutes, WorldSettings.FewestMinutes, WorldSettings.MostMinutes) });
            }
        }
    }

    public static decimal FewestMinutes => WorldSettings.FewestMinutes;

    public static decimal MostMinutes => WorldSettings.MostMinutes;

    private WorldSettings Settings => _settings.Current.World ?? new();

    private RegionId? RegionInView => _maps.Map(_maps.Active).RegionInView;

    protected override void OnShown() => Refresh();

    protected override IDisposable? Lease() => _world.Use(WorldParts.Standings);

    private void Change(WorldSettings settings)
    {
        if (settings != Settings)
        {
            _settings.Change(s => s with { World = settings });
            OnPropertyChanged(string.Empty);
            Refresh();
        }
    }

    private void Refresh()
    {
        // Names cost requests, so nothing is looked up for a panel that nobody sees.
        if (!IsShown)
        {
            return;
        }

        _region = RegionInView;
        var picture = _situation.Kills;
        Guesses = [.. picture.Camps.Where(camp => IsInScope(camp.System)).Select(Make), .. picture.Gangs.Where(gang => IsInScope(gang.System)).Select(Make)];
        Items = [.. picture.Kills.Where(kill => (Settings.Pods || !kill.IsPod) && IsInScope(kill.System)).Take(Most).Select(Make)];
        Whose = Items.Count > 0 ? WorldText.Whose(_situation) : null;
        Empty = Items.Count > 0 ? null
            : !_world.HasInternet ? Strings.LensNoInternet
            : !Settings.Kills ? Strings.KillsOff
            : picture.Kills.IsEmpty ? Strings.KillsNothingYet
            : Strings.KillsAllHidden;
    }

    private bool IsInScope(SystemId system) => Settings.Scope switch
    {
        KillScope.Region => _region is not { } region || _maps.Data.Find(system)?.Region == region,
        KillScope.Jumps5 => IsWithin(system, 5),
        KillScope.Jumps10 => IsWithin(system, 10),
        KillScope.Jumps20 => IsWithin(system, 20),
        _ => true,
    };

    private bool IsWithin(SystemId system, int jumps) => _live.NearestTo(system) is { } near && near.Jumps <= jumps;

    private string? DistanceTo(SystemId system) => _live.NearestTo(system) is { } near ? Strings.Format(Strings.JumpsFrom, near.Jumps, near.Character.Name) : null;

    private static string Side(DateTimeOffset time, string? distance) => time.ToLocalTime().ToString("t", Strings.Culture) + (distance is null ? "" : $" · {distance}");

    private Row Make(Kill kill)
    {
        var level = Standings.LevelOf(_situation.Standings?.Of(kill.Victim.Alliance, kill.Victim.Corporation));
        string standing = level == StandingLevel.Neutral ? "" : $" · {Strings.GroundStandings}: {WorldText.Of(level)}";
        return new(
            $"{_maps.Name(kill.System)} · {WorldText.Ship(kill, _maps, _world)}",
            $"{WorldText.Of(kill.Victim, _maps, _world)}{standing}\n{Strings.Format(Strings.KilledBy, WorldText.Of(kill.FinalBlow, _maps, _world), kill.Attackers)} · {WorldText.Isk(kill.Value)}",
            level != StandingLevel.Neutral ? LensColours.OfStanding(level - StandingLevel.Neutral) : kill.IsPod ? Pod : Loss, Show(kill.System), Side(kill.Time, DistanceTo(kill.System)), Strings.OpenZKillboard, new AsyncRelayCommand(() => _services.OpenAsync(PageOf(kill))));
    }

    private Row Make(GateCamp camp) => new(
        Strings.Format(Strings.CampAt, _maps.Name(camp.System), _maps.Name(camp.Gate)),
        Strings.Format(Strings.CampSays, camp.Victims, camp.Pilots) + (WorldText.Dangers(camp) is { Length: > 0 } dangers ? $" · {dangers}" : ""),
        Danger, Show(camp.System), Side(camp.Last, DistanceTo(camp.System)));

    private Row Make(Gang gang) => new(
        Strings.Format(Strings.GangIn, _maps.Name(gang.System)),
        $"{Strings.Format(Strings.GangSays, gang.Pilots, gang.Kills, WorldText.Of(gang.Leader, _maps, _world))}\n{string.Join(" → ", gang.Path.Select(stop => _maps.Name(stop.System)))}",
        Danger, Show(gang.System), Side(gang.Last, DistanceTo(gang.System)));

    private RelayCommand Show(SystemId system) => new(() => _navigation.ShowSystem(system));

    public static Uri PageOf(Kill kill) => new($"https://zkillboard.com/kill/{kill.Id}/");
}

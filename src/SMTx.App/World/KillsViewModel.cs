using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Events;
using SMTx.App.Intel;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Intel;
using SMTx.Core.Kills;
using SMTx.Core.Organisations;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>The kills of the last while.</summary>
public sealed partial class KillsViewModel : KillPanelViewModel
{
    private const int Most = 100;

    private readonly Situation _situation;
    private readonly ISystemServices _services;

    public KillsViewModel(string id, LiveData live, WorldData world, Situation situation, MapWorkspace maps, Navigation navigation, SettingsService settings, ISystemServices services, SystemActions actions)
        : base(id, live, world, situation, maps, navigation, settings)
    {
        (_situation, _services) = (situation, services);
        List = new EventRows(live, maps, navigation, actions, (settings.Current.Feed ?? new()).KillMode, mode => settings.Change(s => s with { Feed = (s.Feed ?? new()) with { KillMode = mode } }));
        situation.StandingsChanged += Refresh;
        OnDispose(() => situation.StandingsChanged -= Refresh);
    }

    public static PanelInfo Info(LiveData live, WorldData world, Situation situation, MapWorkspace maps, Navigation navigation, SettingsService settings, ISystemServices services, SystemActions actions) => new(
        "kills", () => Strings.PanelKills, Icons.Kills, id => new KillsViewModel(id, live, world, situation, maps, navigation, settings, services, actions));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TabName))]
    public partial IReadOnlyList<EventItem> Items { get; private set; } = [];

    public override string? TabName => Counted(Strings.PanelKills, Items.Count, Most);

    public EventRows List { get; }

    /// <summary>Whose standings these are. Null if there is only one character, or nothing to see.</summary>
    [ObservableProperty]
    public partial string? Whose { get; private set; }

    public bool ShowPods
    {
        get => Settings.Pods;
        set => Change(Settings with { Pods = value });
    }

    protected override IDisposable? Lease() => World.Use(WorldParts.Standings);

    protected override void OnSettingsChanged() => OnPropertyChanged(nameof(ShowPods));

    protected override void Fill(KillPicture picture)
    {
        Items = [.. picture.Kills.Where(kill => (Settings.Pods || !kill.IsPod) && IsInScope(kill.System)).Take(Most).Select(Make)];
        List.Show(Items);
        Whose = Items.Count > 0 ? WorldText.Whose(_situation) : null;
        Empty = Items.Count > 0 ? null : WhyNoKills(picture) ?? Strings.KillsAllHidden;
    }

    private EventItem Make(Kill kill)
    {
        // Names and standings can become known later.
        var level = Standings.LevelOf(_situation.Standings?.Of(kill.Victim.Alliance, kill.Victim.Corporation));
        var near = Near(kill.System);
        string victim = WorldText.Of(kill.Victim, Maps, World) + (level == StandingLevel.Neutral ? "" : $" · {Strings.GroundStandings}: {WorldText.Of(level)}");
        string killer = Strings.Format(Strings.KilledBy, WorldText.Of(kill.FinalBlow, Maps, World), kill.Attackers);
        var victimMark = NameMark.Of(_situation, kill.Victim.Alliance, World.NameOf(kill.Victim.Alliance));
        var killerMark = NameMark.Of(_situation, kill.FinalBlow?.Alliance, World.NameOf(kill.FinalBlow?.Alliance));
        string? ticker = kill.Victim.Alliance is { } alliance ? World.TickerOf(alliance) : null;
        var tickerMark = NameMark.Of(_situation, kill.Victim.Alliance, ticker) is { } mark ? mark with { Value = "" } : null;
        return Made.Get(kill.Id, (kill, level, near, victim, killer, victimMark, killerMark, ticker, tickerMark), () =>
        {
            var ship = new IntelWord(WorldText.Ship(kill, Maps, World), IntelPartKind.Ship, false);
            string worth = WorldText.Isk(kill.Value);
            var kind = EventLook.Of(kill);
            var item = Item(kill.Id, kill.Time, kill.System, near, kind, victim, Strings.SourceKills, [[ship, Plain($" · {worth}")], NameWords.Of(killer, killerMark)], [[ship]], worth, new AsyncRelayCommand(() => _services.OpenAsync(PageOf(kill)))) with { SenderMark = victimMark, Overview = WorldText.OverviewOf(kill, World), Ticker = ticker, TickerMark = tickerMark };
            return level == StandingLevel.Neutral ? item : item with { Standing = LensColours.OfStanding(level - StandingLevel.Neutral) };
        });
    }

    public static Uri PageOf(Kill kill) => new($"https://zkillboard.com/kill/{kill.Id}/");
}

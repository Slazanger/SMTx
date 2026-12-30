using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Details;
using SMTx.App.Intel;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Travel;
using SMTx.App.World;
using SMTx.Core.Maps;

namespace SMTx.App.Regions;

/// <summary>A region that a gate joins to the selected one.</summary>
/// <param name="Select">Makes it the selected region.</param>
/// <param name="Show">Opens its map.</param>
public sealed record RegionNeighbour(string Name, string Gates, IRelayCommand Select, IRelayCommand Show)
{
    public string Summary => $"{Name} · {Gates}";
}

/// <summary>Everything about the selected region, in four tabs. It stands beside the overview, and only works out the tab on show.</summary>
public sealed partial class RegionInspectorViewModel : ObservableObject, IDisposable
{
    public const WorldParts Parts = WorldParts.Activity | WorldParts.Sovereignty | WorldParts.Standings | WorldParts.Incursions | WorldParts.Insurgencies | WorldParts.Storms;

    private const int MostReports = 20;

    private readonly RegionsViewModel _regions;
    private readonly RegionGraph _graph;
    private readonly RegionFacts _facts;
    private readonly RegionOwners _owners;
    private readonly MapWorkspace _maps;
    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly Situation _situation;
    private readonly RouteService _routes;
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;

    // Whom the inspector lets stand out on the maps.
    private long? _highlighted;
    private RegionItem? _neighboursOf;

    internal RegionInspectorViewModel(RegionsViewModel regions, RegionGraph graph, RegionFacts facts, RegionOwners owners, MapWorkspace maps, LiveData live, WorldData world, Situation situation, RouteService routes, Navigation navigation, SettingsService settings) =>
        (_regions, _graph, _facts, _owners, _maps, _live, _world, _situation, _routes, _navigation, _settings) = (regions, graph, facts, owners, maps, live, world, situation, routes, navigation, settings);

    /// <summary>The selected region. Null for none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRegion), nameof(Name), nameof(Faction))]
    public partial RegionItem? Region { get; private set; }

    public bool HasRegion => Region is not null;

    public string Name => Region?.Name ?? "";

    public string? Faction => Region?.Faction;

    public RegionTab Tab
    {
        get => Saved.Tab;
        set
        {
            if (value != Tab)
            {
                _settings.Change(s => s with { Regions = (s.Regions ?? new()) with { Tab = value } });
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsOverview));
                OnPropertyChanged(nameof(IsActivity));
                OnPropertyChanged(nameof(IsSovereignty));
                OnPropertyChanged(nameof(IsRoutes));
                Refresh(Region);
            }
        }
    }

    // For the four buttons. One that goes up says nothing: the one that goes down does.
    public bool IsOverview
    {
        get => Tab == RegionTab.Overview;
        set => Tab = value ? RegionTab.Overview : Tab;
    }

    public bool IsActivity
    {
        get => Tab == RegionTab.Activity;
        set => Tab = value ? RegionTab.Activity : Tab;
    }

    public bool IsSovereignty
    {
        get => Tab == RegionTab.Sovereignty;
        set => Tab = value ? RegionTab.Sovereignty : Tab;
    }

    public bool IsRoutes
    {
        get => Tab == RegionTab.Routes;
        set => Tab = value ? RegionTab.Routes : Tab;
    }

    [ObservableProperty]
    public partial IReadOnlyList<Fact> Summary { get; private set; } = [];

    /// <summary>How many systems there are of each kind of security.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<Fact> Security { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<RegionNeighbour> Neighbours { get; private set; } = [];

    /// <summary>What EVE counted in one hour. Empty while that is not known.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<Metric> Metrics { get; private set; } = [];

    [ObservableProperty]
    public partial string? MetricsTime { get; private set; }

    [ObservableProperty]
    public partial string? NoMetrics { get; private set; }

    /// <summary>What goes on there for a while, and kills that came in one by one.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<Fact> Events { get; private set; } = [];

    /// <summary>What intel channels said about systems of the region in the last hour, the newest first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<Fact> Reports { get; private set; } = [];

    /// <summary>Everybody who holds something, those with the most first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OwnerItem> Owners { get; private set; } = [];

    [ObservableProperty]
    public partial string? HeldText { get; private set; }

    [ObservableProperty]
    public partial string? Unclaimed { get; private set; }

    /// <summary>Why nobody is listed. Null if somebody is, or if nobody holds anything.</summary>
    [ObservableProperty]
    public partial string? NoOwners { get; private set; }

    [ObservableProperty]
    public partial string? Whose { get; private set; }

    /// <summary>Where the active character is and goes, seen from this region.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<Fact> RouteFacts { get; private set; } = [];

    public string OpenRouteText => Strings.Format(Strings.OpenPanelNamed, Strings.PanelRoute);

    private RegionsSettings Saved => _settings.Current.Regions ?? new();

    private string WhyUnknown => _world.HasInternet ? Strings.LensWaiting : Strings.LensNoInternet;

    /// <summary>Works out the tab on show again. Lists that say the same stay the same.</summary>
    internal void Refresh(RegionItem? region)
    {
        Region = region;
        if (region is null)
        {
            return;
        }

        switch (Tab)
        {
            case RegionTab.Activity:
                RefreshActivity(region.Id);
                break;
            case RegionTab.Sovereignty:
                Owners = Keep(Owners, _owners.Make(region.Id, Owners, ToggleHighlight));
                HeldText = _world.Sovereignty is null ? null : _owners.HeldText(region.Id);
                Unclaimed = _owners.Unclaimed(region.Id);
                NoOwners = _world.Sovereignty is null ? WhyUnknown : null;
                Whose = WorldText.Whose(_situation);
                break;
            case RegionTab.Routes:
                RouteFacts = Keep(RouteFacts, [.. RouteFactsOf(region.Id)]);
                break;
            default:
                Summary = Keep(Summary, [.. SummaryOf(region)]);
                RefreshPlaces(region);
                break;
        }
    }

    public void Dispose() => EndHighlight();

    [RelayCommand]
    private void OpenRoute() => _navigation.ShowPanel(RouteViewModel.PanelId);

    /// <summary>The old list if it says the same, so that nobody draws it again.</summary>
    private static IReadOnlyList<T> Keep<T>(IReadOnlyList<T> before, IReadOnlyList<T> now) => before.SequenceEqual(now) ? before : now;

    /// <summary>Lets somebody stand out on the map in use, and goes there. Again, it ends that.</summary>
    private void ToggleHighlight(long owner)
    {
        if (_highlighted == owner && _maps.HighlightedOwner == owner)
        {
            EndHighlight();
            return;
        }

        _highlighted = owner;
        _maps.HighlightOwner(owner, show: true);
        _navigation.ShowRegion(Region!.Id);
    }

    private void EndHighlight()
    {
        // Another panel can have chosen somebody else since.
        if (_highlighted is not null && _maps.HighlightedOwner == _highlighted)
        {
            _maps.HighlightOwner(null);
        }

        _highlighted = null;
    }

    private IEnumerable<Fact> SummaryOf(RegionItem region)
    {
        yield return new(Strings.ColumnSystems, RegionFacts.Say(_owners.SystemsIn(region.Id)));
        yield return new(Strings.Stations, RegionFacts.Say(_maps.Data.Systems.Where(system => system.Region == region.Id).Sum(system => system.NpcStations)));
        yield return new(Strings.Faction, region.Faction ?? Strings.FactionNone);
        yield return new(Strings.LargestOwner, _world.Sovereignty is null ? WhyUnknown : _facts.LargestOwner(region.Id, asks: true) ?? Strings.OwnerNotKnown) { Mark = _facts.LargestOwnerMark(region.Id) };
        if (region.Standing is { } standing)
        {
            yield return new(WorldText.Whose(_situation) ?? Strings.GroundStandings, RegionFacts.TextOf(standing));
        }
    }

    /// <summary>What never changes about a region.</summary>
    private void RefreshPlaces(RegionItem region)
    {
        if (region == _neighboursOf)
        {
            return;
        }

        _neighboursOf = region;
        int all = _owners.SystemsIn(region.Id);
        Security =
        [
            .. _maps.Data.Systems.Where(system => system.Region == region.Id).CountBy(system => system.Security.Class).OrderBy(kind => kind.Key)
                .Select(kind => new Fact(WorldText.Of(kind.Key), $"{RegionFacts.Say(kind.Value)} ({WorldText.Percent((double)kind.Value / all)})")),
        ];
        Neighbours =
        [
            .. _graph.NeighboursOf(region.Id).Select(id => _regions.Find(id)!).OrderBy(other => other.Name, StringComparer.Create(Strings.Culture, ignoreCase: true)).Select(other => new RegionNeighbour(
                other.Name, Strings.Format(Strings.GateCount, _graph.GatesBetween(region.Id, other.Id)), new RelayCommand(() => _regions.Selected = other), new RelayCommand(() => _regions.Open(other)))),
        ];
    }

    private void RefreshActivity(RegionId region)
    {
        Metrics = Keep(Metrics, _facts.ActivityIn(region) is not { } hour ? [] :
        [
            new(Strings.LensTravel, RegionFacts.Say(hour.Jumps)), new(Strings.ShipLosses, RegionFacts.Say(hour.ShipKills)),
            new(Strings.PodLosses, RegionFacts.Say(hour.PodKills)), new(Strings.LensRatting, RegionFacts.Say(hour.NpcKills)),
        ]);
        (MetricsTime, NoMetrics) = (_facts.ActivityTime, _world.Activity is null ? WhyUnknown : null);
        Events = Keep(Events, [.. EventsOf(region)]);
        Reports = Keep(Reports,
        [
            .. _live.Intel.Reports.Where(report => report.Places.Any(place => place.System is { } system && IsIn(system, region))).Reverse().Take(MostReports)
                .Select(report => new Fact($"{report.Time.ToLocalTime().ToString("t", Strings.Culture)} · {IntelViewModel.StateOf(report)}", string.Join("\n", report.Messages.Select(message => message.Text)))),
        ]);
    }

    private IEnumerable<Fact> EventsOf(RegionId region)
    {
        var kills = _situation.Kills.Systems.Where(system => IsIn(system.Key, region)).Select(system => system.Value).ToList();
        if (kills.Count > 0)
        {
            int minutes = Math.Clamp((_settings.Current.World ?? new()).KillMinutes, WorldSettings.FewestMinutes, WorldSettings.MostMinutes);
            yield return new($"{Strings.LensIntel} · {Strings.Format(Strings.LastMinutes, minutes)}", Strings.Format(Strings.ShipsAndPods, kills.Sum(system => system.Ships), kills.Sum(system => system.Pods)));
        }

        foreach (var incursion in (_world.Incursions?.Incursions ?? []).Where(incursion => IsIn(incursion.Staging, region)))
        {
            yield return new(Strings.Incursions, $"{WorldText.Of(incursion.State)} · {Strings.Format(Strings.IncursionInfluence, WorldText.Percent(incursion.Influence))}\n{Strings.Format(Strings.IncursionStaging, _maps.Name(incursion.Staging))}");
        }

        foreach (var insurgency in _world.Insurgencies?.Insurgencies ?? [])
        {
            if (insurgency.Systems.Count(system => IsIn(system.System, region)) is > 0 and var systems)
            {
                yield return new(Strings.Insurgencies, $"{_maps.Name(insurgency.Pirates)}\n{Strings.Format(Strings.SystemCount, systems)}");
            }
        }

        foreach (var storm in _world.Storms?.Storms ?? [])
        {
            int systems = _world.Storms!.Effects.Count(system => IsIn(system.Key, region) && system.Value.Any(effect => effect.Storm == storm));
            if (systems > 0)
            {
                yield return new(Strings.Storm, $"{WorldText.NameOf(storm.Kind)} · {_maps.Name(storm.Center)}\n{Strings.Format(Strings.SystemCount, systems)}");
            }
        }
    }

    private IEnumerable<Fact> RouteFactsOf(RegionId region)
    {
        if (_live.ActiveCharacter is { System: { } place } character)
        {
            yield return new(Strings.CurrentSystem, _live.Characters.Length > 1 ? $"{_maps.Name(place)} ({character.Name})" : _maps.Name(place));
            var nearest = _maps.Data.Systems.Where(system => system.Region == region).Select(system => (system.Id, Jumps: _live.JumpsBetween(place, system.Id)))
                .Where(system => system.Jumps is not null).OrderBy(system => system.Jumps).ThenBy(system => system.Id.Value).FirstOrDefault();
            if (nearest.Jumps is { } jumps and > 0)
            {
                yield return new(Strings.NearestSystem, $"{_maps.Name(nearest.Id)} · {Strings.Format(Strings.JumpsShort, jumps)}");
            }
        }

        if (_routes.Stops is [.., var last])
        {
            yield return new(Strings.CharacterDestination, _maps.Name(last));
            yield return new(Strings.RouteInRegion, RegionFacts.Say(_routes.Route.Steps.Count(step => IsIn(step.System, region))));
        }
        else
        {
            yield return new(Strings.CurrentRoute, Strings.NoRoute);
        }
    }

    private bool IsIn(SystemId system, RegionId region) => _maps.Data.Find(system)?.Region == region;
}

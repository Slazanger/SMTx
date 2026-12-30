using System.Globalization;
using System.Runtime.CompilerServices;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Alerts;
using SMTx.App.Characters;
using SMTx.App.Intel;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Scans;
using SMTx.App.Settings;
using SMTx.App.Travel;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Core.Scans;
using SMTx.Core.Sovereignty;
using SMTx.Core.Universe;
using SMTx.Map;

namespace SMTx.App.Details;

/// <param name="Copy">What a button beside it copies. Null for no button.</param>
public sealed record Fact(string Label, string Value, string? Copy = null)
{
    /// <summary>The standing towards an alliance in the value. Null without one.</summary>
    public NameMark? Mark { get; init; }

    /// <summary>What that button says.</summary>
    public string CopyText => $"{Strings.CopyValue}: {Label}";
}

/// <param name="Services">What it offers, the most telling first.</param>
public sealed record StationItem(string Name, string Services);

/// <summary>One number of the hour that EVE counted last.</summary>
/// <param name="Change">How it was different an hour before. Null if that is not known.</param>
public sealed record Metric(string Name, string Value, string? Change = null)
{
    /// <summary>What a screen reader says.</summary>
    public override string ToString() => $"{Name}: {Value}{(Change is null ? "" : $" ({Change})")}";
}

/// <summary>A system one gate away.</summary>
/// <param name="Region">Only when it is in another region.</param>
/// <param name="Select">Makes it the selected system and leaves the map where it is.</param>
/// <param name="Show">Brings the map there too.</param>
public sealed record Neighbour(string Name, string Security, SKColor Colour, SKColor TextColour, string? Region, IRelayCommand Select, IRelayCommand Show)
{
    public string Summary => $"{Security} {Name}{(Region is null ? "" : $" · {Region}")}";
}

/// <summary>What a piece of news is about, for the parts of the panel that have only some of it.</summary>
internal enum NewsKind
{
    Other,

    /// <summary>Kills and camps.</summary>
    Recent,

    /// <summary>Goes on now, for a while.</summary>
    Event,

    /// <summary>A way out that is no gate.</summary>
    Way,

    /// <summary>The player's characters have something there.</summary>
    Own,
}

/// <summary>Everything about the selected system: a summary, and a tab each for getting there, for what happened there and for all that is known.</summary>
public sealed partial class DetailsViewModel : PanelViewModel
{
    public const string PanelId = "details";

    private readonly MapWorkspace _maps;
    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly Situation _situation;
    private readonly TravelService _travel;
    private readonly ScanService _scans;
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;

    // What the lists said last. One that says the same again is the same object, so that nobody draws it again.
    private readonly Dictionary<string, object> _lists = [];
    private (SystemId System, MapOptions Options, IReadOnlyList<Neighbour> List)? _neighbours;

    public DetailsViewModel(string id, MapWorkspace maps, LiveData live, WorldData world, Situation situation, TravelService travel, ScanService scans, Navigation navigation, SettingsService settings, SystemActions actions, CharacterSwitchViewModel characters)
        : base(id)
    {
        (_maps, _live, _world, _situation, _travel, _scans, _navigation, _settings, Actions, Characters) = (maps, live, world, situation, travel, scans, navigation, settings, actions, characters);
        world.Changed += OnWorldChanged;
        travel.Routes.Changed += OnRoutesChanged;
        travel.Game.Changed += TellRoute;
        live.CharactersChanged += TellRoute;
        scans.Changed += TellNews;
        situation.KillsChanged += TellNews;
        situation.StandingsChanged += TellNews;
        situation.ClonesChanged += TellNews;
        navigation.SelectionChanged += OnSelectionChanged;
        settings.Changed += OnSettingsChanged;
        live.IntelChanged += OnIntelChanged;
        OnDispose(() =>
        {
            world.Changed -= OnWorldChanged;
            travel.Routes.Changed -= OnRoutesChanged;
            travel.Game.Changed -= TellRoute;
            live.CharactersChanged -= TellRoute;
            scans.Changed -= TellNews;
            situation.KillsChanged -= TellNews;
            situation.StandingsChanged -= TellNews;
            situation.ClonesChanged -= TellNews;
            navigation.SelectionChanged -= OnSelectionChanged;
            settings.Changed -= OnSettingsChanged;
            live.IntelChanged -= OnIntelChanged;
        });

        void OnWorldChanged(WorldParts parts) => TellNews();

        void TellNews()
        {
            if (IsShown)
            {
                Tell(nameof(News), nameof(Recent), nameof(Events), nameof(Own), nameof(Ways), nameof(Facts), nameof(Summary), nameof(Owner), nameof(OwnerMark), nameof(Metrics), nameof(MetricsTime), nameof(NoMetrics), nameof(HasKills));
            }
        }

        void TellRoute()
        {
            if (IsShown)
            {
                Tell(nameof(ForWhom), nameof(RouteTitle), nameof(RouteFacts), nameof(HasRoute));
            }
        }

        void OnRoutesChanged()
        {
            TellNews();
            TellRoute();
        }

        void OnIntelChanged() => Tell(nameof(Reports), nameof(HasReports));

        void OnSelectionChanged() => OnPropertyChanged(string.Empty);
        void OnSettingsChanged(AppSettings before)
        {
            if (before.MapOptions != settings.Current.MapOptions)
            {
                Tell(nameof(Neighbours), nameof(SecurityColour), nameof(SecurityTextColour));
            }

            if (before.Bookmarks != settings.Current.Bookmarks)
            {
                Tell(nameof(HasBookmark), nameof(BookmarkColour), nameof(BookmarkPaint), nameof(BookmarkNote), nameof(BookmarkAlerts));
            }
        }
    }

    public static PanelInfo Info(MapWorkspace maps, LiveData live, WorldData world, Situation situation, TravelService travel, ScanService scans, Navigation navigation, SettingsService settings, SystemActions actions, CharacterSwitchViewModel characters) => new(
        PanelId, () => Strings.PanelDetails, Icons.Details, id => new DetailsViewModel(id, maps, live, world, situation, travel, scans, navigation, settings, actions, characters));

    public SystemActions Actions { get; }

    public bool HasSystem => System is not null;

    public string Name => System is { } system ? Text(system.Name) : "";

    /// <summary>The English name as well when the app shows another language, because chat and other tools use it.</summary>
    public string? OtherName => System is { } system && Name != system.Name.English ? system.Name.English : null;

    /// <summary>Who gets the commands for routes: the active character of the whole app.</summary>
    public CharacterSwitchViewModel Characters { get; }

    /// <summary>The part on show. All parts read the same data, so another one asks for nothing.</summary>
    public DetailsTab Tab
    {
        get => Saved.Tab;
        set
        {
            if (value != Tab)
            {
                Save(saved => saved with { Tab = value });
                Tell(nameof(Tab), nameof(IsOverview), nameof(IsNavigation), nameof(IsActivity), nameof(IsDetails));
            }
        }
    }

    // For the four buttons. One that goes up says nothing: the one that goes down does.
    public bool IsOverview
    {
        get => Tab == DetailsTab.Overview;
        set => Tab = value ? DetailsTab.Overview : Tab;
    }

    public bool IsNavigation
    {
        get => Tab == DetailsTab.Navigation;
        set => Tab = value ? DetailsTab.Navigation : Tab;
    }

    public bool IsActivity
    {
        get => Tab == DetailsTab.Activity;
        set => Tab = value ? DetailsTab.Activity : Tab;
    }

    public bool IsDetails
    {
        get => Tab == DetailsTab.Details;
        set => Tab = value ? DetailsTab.Details : Tab;
    }

    public bool ShowsAdvanced
    {
        get => Saved.ShowsAdvanced;
        set
        {
            if (value != ShowsAdvanced)
            {
                Save(saved => saved with { ShowsAdvanced = value });
                OnPropertyChanged();
            }
        }
    }

    public bool ShowsSeveral
    {
        get => Saved.ShowsSeveral;
        set
        {
            if (value != ShowsSeveral)
            {
                Save(saved => saved with { ShowsSeveral = value });
                OnPropertyChanged();
            }
        }
    }

    public string Security => System?.Security.ToShortText() ?? "";

    public string SecurityName => System is { } system ? WorldText.Of(system.Security.Class) : "";

    public SKColor SecurityColour => System is { } system ? MapTheme.Of(system.Security, _settings.Current.MapOptions) : default;

    public SKColor SecurityTextColour => MapTheme.TextOn(SecurityColour);

    public string Constellation => System is { } system ? Text(_maps.Data[system.Constellation].Name) : "";

    public string Region => System is { } system ? Text(_maps.Data[system.Region].Name) : "";

    /// <summary>Who holds the system. Null while nobody is known to.</summary>
    public string? Owner => WorldText.Owner(Claim, _maps, _world) is { } owner ? $"{Strings.GroundOwner}: {owner}" : null;

    public NameMark? OwnerMark => NameMark.Of(_situation, Claim?.Alliance, _world.NameOf(Claim?.Alliance));

    /// <summary>What the overview says about the system. It has the same rows for every system.</summary>
    public IReadOnlyList<Fact> Summary => System is { } system ? Keep(SummaryOf(system)) : [];

    /// <summary>The NPC stations, from the star outwards.</summary>
    public IReadOnlyList<StationItem> Stations => System is { } system
        ? Keep(_maps.Data.StationsIn(system.Id).Select(station => new StationItem(station.NameIn(_maps.Language, system.Name), string.Join(" · ", station.Operation.Services.Select(Text)))))
        : [];

    /// <summary>All properties of the system.</summary>
    public IReadOnlyList<Fact> Facts => System is { } system ? Keep(FactsOf(system)) : [];

    /// <summary>All that goes on there, as far as it is known.</summary>
    public IReadOnlyList<Fact> News => System is { } system ? Keep(NewsOf(system).Select(news => news.Fact)) : [];

    /// <summary>The part of the news about kills and camps.</summary>
    public IReadOnlyList<Fact> Recent => System is { } system ? Keep(NewsOf(system).Where(news => news.Kind == NewsKind.Recent).Select(news => news.Fact)) : [];

    /// <summary>What a pilot who flies there wants to know first: kills, camps, and what goes on for a while.</summary>
    public IReadOnlyList<Fact> Events => System is { } system ? Keep(NewsOf(system).Where(news => news.Kind is NewsKind.Recent or NewsKind.Event).Select(news => news.Fact)) : [];

    /// <summary>Home stations and jump clones, as far as the map shows them.</summary>
    public IReadOnlyList<Fact> Own => System is { } system ? Keep(NewsOf(system).Where(news => news.Kind == NewsKind.Own).Select(news => news.Fact)) : [];

    /// <summary>Jump bridges and wormholes.</summary>
    public IReadOnlyList<Fact> Ways => System is { } system ? Keep(NewsOf(system).Where(news => news.Kind == NewsKind.Way).Select(news => news.Fact)) : [];

    /// <summary>What EVE counted in one hour. Empty while that is not known.</summary>
    public IReadOnlyList<Metric> Metrics => System is { } system && _world.Activity is { } activity ? Keep(MetricsOf(system, activity[system.Id])) : [];

    /// <summary>Which hour that was.</summary>
    public string? MetricsTime => _world.Activity is { } activity ? Strings.Format(Strings.CountedAt, WorldText.Eve(activity.Time)) : null;

    /// <summary>Why there are no numbers. Null if there are.</summary>
    public string? NoMetrics => _world.Activity is null ? WhyUnknown : null;

    /// <summary>Kills are read one by one, so there is a list of them.</summary>
    public bool HasKills => _situation.HasKills;

    public IReadOnlyList<Neighbour> Neighbours
    {
        get
        {
            if (System is not { } system)
            {
                return [];
            }

            var options = _settings.Current.MapOptions;
            if (_neighbours is not { } known || known.System != system.Id || known.Options != options)
            {
                _neighbours = known = (system.Id, options, [.. _maps.Data.NeighboursOf(system.Id).Select(other => Make(other, system, options))]);
            }

            return known.List;
        }
    }

    public string NeighbourCount => Neighbours.Count.ToString(CultureInfo.CurrentCulture);

    /// <summary>Who gets a destination. Null if there is only one character, or none.</summary>
    public string? ForWhom => _live.Characters.Length > 1 && _live.ActiveCharacter is { } character ? $"{Strings.ForCharacter}: {character.Name}" : null;

    public string RouteTitle => _travel.Routes.Traveller is { } traveller ? $"{Strings.CurrentRoute} · {traveller}" : Strings.CurrentRoute;

    public bool HasRoute => !_travel.Routes.Stops.IsEmpty;

    /// <summary>Where the active character is and goes, as far as it is known.</summary>
    public IReadOnlyList<Fact> RouteFacts => Keep(RouteFactsOf(_travel.Routes));

    public string OpenRouteText => Strings.Format(Strings.OpenPanelNamed, Strings.PanelRoute);

    public string OpenIntelText => Strings.Format(Strings.OpenPanelNamed, Strings.PanelIntel);

    public string OpenKillsText => Strings.Format(Strings.OpenPanelNamed, Strings.PanelKills);

    public bool HasBookmark => Bookmark is not null;

    public IReadOnlyList<Choice<string>> BookmarkColours { get; } = Bookmarks.Colours;

    public Choice<string>? BookmarkColour
    {
        get => BookmarkColours.FirstOrDefault(choice => choice.Value == Bookmark?.Colour);
        set
        {
            if (value is not null && Bookmark is { } bookmark)
            {
                _settings.Put(bookmark with { Colour = value.Value });
            }
        }
    }

    public SKColor BookmarkPaint => Bookmark?.ColourOf() ?? default;

    public string BookmarkNote
    {
        get => Bookmark?.Note ?? "";
        set
        {
            if (Bookmark is { } bookmark)
            {
                _settings.Put(bookmark with { Note = string.IsNullOrWhiteSpace(value) ? null : value });
            }
        }
    }

    public bool BookmarkAlerts
    {
        get => Bookmark?.Alerts == true;
        set
        {
            if (Bookmark is { } bookmark)
            {
                _settings.Put(bookmark with { Alerts = value });
            }
        }
    }

    private Bookmark? Bookmark => System is { } system ? _settings.Find(system.Id) : null;

    /// <summary>What was said about this system in the last hour, the newest first.</summary>
    public IReadOnlyList<Fact> Reports => _navigation.Selected is not { } id ? [] : Keep(
        _live.Intel.Reports.Where(report => report.Places.Any(place => place.System == id)).Reverse()
            .Select(report => new Fact($"{report.Time.ToLocalTime().ToString("t", Strings.Culture)} · {IntelViewModel.StateOf(report)}", string.Join("\n", report.Messages.Select(message => message.Text)))));

    public bool HasReports => Reports.Count > 0;

    private SolarSystem? System => _navigation.Selected is { } id ? _maps.Data.Find(id) : null;

    private SystemClaim? Claim => System is { } system ? _world.Sovereignty?.Find(system.Id) : null;

    private string WhyUnknown => _world.HasInternet ? Strings.LensWaiting : Strings.LensNoInternet;

    private DetailsSettings Saved => _settings.Current.Details ?? new();

    public static string InvasionText(InvasionOutcome outcome) => outcome switch
    {
        InvasionOutcome.EdencomFortress => Strings.InvasionEdencomFortress,
        InvasionOutcome.EdencomMinorVictory => Strings.InvasionEdencomMinorVictory,
        InvasionOutcome.TriglavianMinorVictory => Strings.InvasionTriglavianMinorVictory,
        _ => "",
    };

    [RelayCommand]
    private void OpenRoute() => _navigation.ShowPanel(RouteViewModel.PanelId);

    [RelayCommand]
    private void OpenIntel() => _navigation.ShowPanel("intel");

    [RelayCommand]
    private void OpenKills() => _navigation.ShowPanel("kills");

    [RelayCommand]
    private Task Copy(string text) => Actions.CopyAsync(text);

    private void Tell(params ReadOnlySpan<string> names)
    {
        foreach (string name in names)
        {
            OnPropertyChanged(name);
        }
    }

    private void Save(Func<DetailsSettings, DetailsSettings> change) => _settings.Change(s => s with { Details = change(s.Details ?? new()) });

    /// <summary>The list that a property gave last if it says the same.</summary>
    private IReadOnlyList<T> Keep<T>(IEnumerable<T> items, [CallerMemberName] string name = "")
    {
        IReadOnlyList<T> now = [.. items];
        if (_lists.GetValueOrDefault(name) is IReadOnlyList<T> before && before.SequenceEqual(now))
        {
            return before;
        }

        _lists[name] = now;
        return now;
    }

    private Neighbour Make(SolarSystem other, SolarSystem system, MapOptions options)
    {
        var colour = MapTheme.Of(other.Security, options);
        return new(Text(other.Name), other.Security.ToShortText(), colour, MapTheme.TextOn(colour), other.Region == system.Region ? null : Text(_maps.Data[other.Region].Name),
            new RelayCommand(() => _navigation.Select(other.Id)), new RelayCommand(() => _navigation.ShowSystem(other.Id)));
    }

    private IEnumerable<Metric> MetricsOf(SolarSystem system, SystemActivity hour)
    {
        yield return new(Strings.LensTravel, Say(hour.Jumps));
        yield return new(Strings.ShipLosses, Say(hour.ShipKills));
        yield return new(Strings.PodLosses, Say(hour.PodKills));
        yield return new(Strings.LensRatting, Say(hour.NpcKills), _world.NpcChange?.GetValueOrDefault(system.Id) is { } change ? Strings.Format(Strings.ChangeShort, WorldText.Signed(change)) : null);

        static string Say(int number) => number.ToString("N0", Strings.Culture);
    }

    private IEnumerable<Fact> RouteFactsOf(RouteService routes)
    {
        if (routes.Traveller is { } traveller && routes.PlaceOf(traveller) is { } place)
        {
            yield return new(Strings.CurrentSystem, _maps.Name(place));
        }

        if (routes.HasOwnStart && routes.Start is { } start)
        {
            yield return new(Strings.JumpStart, _maps.Name(start));
        }

        if (routes.Stops is not [.., var last])
        {
            yield break;
        }

        yield return new(Strings.CharacterDestination, _maps.Name(last));
        if (routes.Route.Jumps > 0)
        {
            yield return new(Strings.LensTravel, routes.Route.Jumps.ToString(CultureInfo.CurrentCulture));
        }

        string? state = routes.Start is null ? Strings.RouteNoStart
            : routes.Route.Unreachable is { } stop ? Strings.Format(Strings.RouteNoWay, _maps.Name(stop))
            : _travel.Game.RouteNews;
        if (state is not null)
        {
            yield return new(Strings.RouteStatus, state);
        }
    }

    private IEnumerable<Fact> SummaryOf(SolarSystem system)
    {
        yield return new(Strings.Security, Strings.Format(Strings.SecurityValue, system.Security.ToShortText(), system.Security.ToExactText(), WorldText.Of(system.Security.Class)));
        yield return new(Strings.Constellation, Constellation);
        yield return new(Strings.Region, Region);
        yield return new(Strings.GroundOwner, OwnerText()) { Mark = OwnerMark };
        yield return new(Strings.Faction, _maps.Data[system.Region].Faction is { } faction ? Text(faction) : Strings.FactionNone);
        yield return new(Strings.Radius, Strings.Format(Strings.RadiusValue, system.RadiusAu));
    }

    /// <summary>Who holds the system, or why nobody is named.</summary>
    private string OwnerText() => _world.Sovereignty is null ? WhyUnknown
        : WorldText.Owner(Claim, _maps, _world) is { } owner ? owner + (Claim!.IsCapital ? $"\n{Strings.OwnerCapital}" : "")
        : Strings.OwnerNotKnown;

    private IEnumerable<Fact> FactsOf(SolarSystem system)
    {
        yield return new(Strings.OrderName, Name, Name);
        if (OtherName is { } english)
        {
            yield return new(Strings.EnglishName, english, english);
        }

        string id = system.Id.Value.ToString(CultureInfo.InvariantCulture);
        yield return new(Strings.SystemNumber, id, id);
        foreach (var fact in SummaryOf(system))
        {
            yield return fact.Label == Strings.Security ? fact with { Copy = system.Security.ToExactText() } : fact;
        }

        if (system.Invasion != InvasionOutcome.None)
        {
            yield return new(Strings.Invasion, InvasionText(system.Invasion));
        }

        string[] also = [.. new[]
        {
            (SystemFeatures.BlueStar, Strings.BlueStar), (SystemFeatures.IceBelt, Strings.IceBelt), (SystemFeatures.JoveObservatory, Strings.JoveObservatory), (SystemFeatures.JoveGate, Strings.JoveGate),
        }.Where(feature => system.Features.HasFlag(feature.Item1)).Select(feature => feature.Item2)];
        if (also.Length > 0)
        {
            yield return new(Strings.AlsoHere, string.Join("\n", also));
        }

        foreach (var point in _maps.Data.PointsOfInterest.Where(point => point.System == system.Id))
        {
            yield return new(point.Kind == PointOfInterestKind.MarketHub ? Strings.MarketHub : Strings.PointOfInterest, Text(point.Description));
        }
    }

    protected override IDisposable? Lease() =>
        _world.Use(WorldParts.Activity | WorldParts.Sovereignty | WorldParts.Campaigns | WorldParts.War | WorldParts.Incursions | WorldParts.Insurgencies | WorldParts.Storms | WorldParts.Standings);

    protected override void OnShown() => OnPropertyChanged(string.Empty);

    /// <summary>What the active character thinks of the owner, and a line for each character who thinks otherwise. Empty if nobody is known to think anything.</summary>
    private string StandingsOf(SystemClaim claim)
    {
        var lines = new List<string>();
        if (_situation.Standings is { } own)
        {
            string text = Say(own.Of(claim.Alliance, claim.Corporation));
            lines.Add(_situation.HasSeveral ? $"{_situation.Judge}: {text}" : text);
        }

        lines.AddRange(_situation.Disagreeing(claim.Alliance, claim.Corporation).Select(other => $"{other.Name}: {Say(other.Standing)}"));
        return string.Join('\n', lines);

        static string Say(double? standing) => $"{WorldText.Of(Standings.LevelOf(standing))}{(standing is { } value ? $" ({value.ToString("+0.#;−0.#;0", Strings.Culture)})" : "")}";
    }

    private IEnumerable<(NewsKind Kind, Fact Fact)> NewsOf(SolarSystem system)
    {
        var now = _situation.Moment;
        if (_scans.Signatures.Of(system.Id).Signatures is { IsEmpty: false } signatures)
        {
            yield return (NewsKind.Other, new(Strings.PanelSignatures, Strings.Format(Strings.SignaturesCount, signatures.Length, signatures.Count(signature => signature.Kind == SignatureKind.Wormhole))));
        }

        foreach (var clones in _situation.Clones.Where(clone => clone.System == system.Id).GroupBy(clone => clone.IsHome).OrderByDescending(clones => clones.Key))
        {
            yield return (NewsKind.Own, new(clones.Key ? Strings.HomeStation : Strings.JumpClones, string.Join('\n', clones.Select(clone =>
                string.Join(" · ", new[] { clone.Character, clone.Name, _maps.NameOf(clone.Place, _world) }.OfType<string>())))));
        }

        foreach (var (label, text) in _travel.Routes.Ways(system.Id, _maps, _live.Now, _travel.Routes.Traveller))
        {
            yield return (NewsKind.Way, new(label, text));
        }

        if (_situation.Kills.Systems.TryGetValue(system.Id, out var kills))
        {
            yield return (NewsKind.Recent, new(Strings.LensIntel, $"{Strings.Format(Strings.ShipsAndPods, kills.Ships, kills.Pods)} · {kills.Last.ToLocalTime().ToString("t", Strings.Culture)}"));
        }

        foreach (var camp in _situation.Kills.Camps.Where(camp => camp.System == system.Id))
        {
            string dangers = WorldText.Dangers(camp);
            yield return (NewsKind.Recent, new(Strings.PossibleCamp, $"{_maps.Name(camp.Gate)}: {Strings.Format(Strings.CampSays, camp.Victims, camp.Pilots)}{(dangers.Length > 0 ? $" · {dangers}" : "")}"));
        }

        if (_world.Sovereignty?.Find(system.Id) is { } claim)
        {
            if (claim.Alliance is not null && StandingsOf(claim) is { Length: > 0 } standings)
            {
                yield return (NewsKind.Other, new(Strings.GroundStandings, standings));
            }

            if (claim.Defence is { } defence)
            {
                yield return (NewsKind.Other, new(Strings.Defence, $"{defence.ToString("0.0", Strings.Culture)}\n{Strings.Format(Strings.DefenceLevels, claim.Strategic, claim.Military, claim.Industrial)}"));
            }

            if (WorldText.Timer(claim, now) is { } timer)
            {
                yield return (NewsKind.Event, new(Strings.Vulnerable, timer));
            }
        }

        foreach (var campaign in (_world.Campaigns?.Campaigns ?? []).Where(campaign => campaign.System == system.Id))
        {
            yield return (NewsKind.Event, new(Strings.Campaign, $"{WorldText.Of(campaign.Kind)}\n{WorldText.State(campaign, now)}"));
        }

        if (_world.War?.Systems.GetValueOrDefault(system.Id) is { } war)
        {
            yield return (NewsKind.Event, new(Strings.LensWar, $"{_maps.Name(war.Occupier)} · {(war.Contest == Core.Factions.Contest.Vulnerable ? Strings.WarVulnerable : WorldText.Of(war.Position))}\n{Strings.Format(Strings.WarProgress, WorldText.Percent(war.Progress))}"));
        }

        foreach (var incursion in (_world.Incursions?.Incursions ?? []).Where(incursion => incursion.Systems.Contains(system.Id)))
        {
            yield return (NewsKind.Event, new(Strings.Incursions, $"{WorldText.Of(incursion.State)} · {Strings.Format(Strings.IncursionInfluence, WorldText.Percent(incursion.Influence))}\n{Strings.Format(Strings.IncursionStaging, _maps.Name(incursion.Staging))}"));
        }

        foreach (var effect in _world.Storms?.Effects.GetValueOrDefault(system.Id, []) ?? [])
        {
            yield return (NewsKind.Event, new(Strings.Storm, $"{WorldText.Of(effect.Storm.Kind)}\n{(effect.Jumps == 0 ? Strings.StormCenter : Strings.Format(effect.IsStrong ? Strings.StormStrong : Strings.StormWeak, _maps.Name(effect.Storm.Center), effect.Jumps))}"));
        }

        if (_world.Hubs.Of(system.Id) is { IsEmpty: false } upgrades)
        {
            yield return (NewsKind.Other, new(Strings.LensUpgrades, string.Join('\n', upgrades.Select(WorldText.Of))));
        }

        foreach (var insurgency in (_world.Insurgencies?.Insurgencies ?? []).SelectMany(insurgency => insurgency.Systems.Where(place => place.System == system.Id).Select(place => (insurgency.Pirates, Place: place))))
        {
            yield return (NewsKind.Event, new(Strings.Insurgencies, $"{_maps.Name(insurgency.Pirates)}\n{Strings.Format(Strings.CorruptionAndSuppression, WorldText.Percent(insurgency.Place.Corruption / 100), insurgency.Place.CorruptionStage, WorldText.Percent(insurgency.Place.Suppression / 100), insurgency.Place.SuppressionStage)}"));
        }
    }

    private string Text(LocalizedName name) => name.In(_maps.Language);
}

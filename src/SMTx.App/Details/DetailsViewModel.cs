using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Alerts;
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
using SMTx.Map;

namespace SMTx.App.Details;

public sealed record Fact(string Label, string Value);

/// <summary>A system one gate away.</summary>
/// <param name="Region">Only when it is in another region.</param>
public sealed record Neighbour(string Name, string Security, SKColor Colour, SKColor TextColour, string? Region, IRelayCommand Show);

/// <summary>Everything about the selected system.</summary>
public sealed partial class DetailsViewModel : PanelViewModel
{
    private readonly MapWorkspace _maps;
    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly Situation _situation;
    private readonly TravelService _travel;
    private readonly ScanService _scans;
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;

    public DetailsViewModel(string id, MapWorkspace maps, LiveData live, WorldData world, Situation situation, TravelService travel, ScanService scans, Navigation navigation, SettingsService settings, SystemActions actions)
        : base(id)
    {
        (_maps, _live, _world, _situation, _travel, _scans, _navigation, _settings, Actions) = (maps, live, world, situation, travel, scans, navigation, settings, actions);
        world.Changed += OnWorldChanged;
        travel.Routes.Changed += TellNews;
        scans.Changed += TellNews;
        situation.KillsChanged += TellNews;
        situation.StandingsChanged += TellNews;
        navigation.SelectionChanged += OnSelectionChanged;
        settings.Changed += OnSettingsChanged;
        live.IntelChanged += OnIntelChanged;
        OnDispose(() =>
        {
            world.Changed -= OnWorldChanged;
            travel.Routes.Changed -= TellNews;
            scans.Changed -= TellNews;
            situation.KillsChanged -= TellNews;
            situation.StandingsChanged -= TellNews;
            navigation.SelectionChanged -= OnSelectionChanged;
            settings.Changed -= OnSettingsChanged;
            live.IntelChanged -= OnIntelChanged;
        });

        void OnWorldChanged(WorldParts parts) => TellNews();

        void TellNews()
        {
            if (IsShown)
            {
                OnPropertyChanged(nameof(News));
                OnPropertyChanged(nameof(HasNews));
            }
        }

        void OnIntelChanged()
        {
            OnPropertyChanged(nameof(Reports));
            OnPropertyChanged(nameof(HasReports));
        }

        void OnSelectionChanged() => OnPropertyChanged(string.Empty);
        void OnSettingsChanged(AppSettings before)
        {
            OnPropertyChanged(nameof(Neighbours));
            if (before.Bookmarks != settings.Current.Bookmarks)
            {
                foreach (string name in new[] { nameof(HasBookmark), nameof(BookmarkColour), nameof(BookmarkPaint), nameof(BookmarkNote), nameof(BookmarkAlerts) })
                {
                    OnPropertyChanged(name);
                }
            }
        }
    }

    public static PanelInfo Info(MapWorkspace maps, LiveData live, WorldData world, Situation situation, TravelService travel, ScanService scans, Navigation navigation, SettingsService settings, SystemActions actions) => new(
        "details", () => Strings.PanelDetails, Icons.Details, id => new DetailsViewModel(id, maps, live, world, situation, travel, scans, navigation, settings, actions));

    public SystemActions Actions { get; }

    public bool HasSystem => System is not null;

    public string Name => System is { } system ? Text(system.Name) : "";

    /// <summary>The English name as well when the app shows another language, because chat and other tools use it.</summary>
    public string? OtherName => System is { } system && Name != system.Name.English ? system.Name.English : null;

    public IReadOnlyList<Fact> Facts => System is { } system ? [.. FactsOf(system)] : [];

    /// <summary>What goes on there, as far as it is known.</summary>
    public IReadOnlyList<Fact> News => System is { } system ? [.. NewsOf(system)] : [];

    public bool HasNews => News.Count > 0;

    public IReadOnlyList<Neighbour> Neighbours => System is not { } system ? [] :
    [
        .. _maps.Data.NeighboursOf(system.Id).Select(other =>
        {
            var colour = MapTheme.Of(other.Security, _settings.Current.MapOptions);
            return new Neighbour(Text(other.Name), other.Security.ToShortText(), colour, MapTheme.TextOn(colour),
                other.Region == system.Region ? null : Text(_maps.Data[other.Region].Name),
                new RelayCommand(() => _navigation.ShowSystem(other.Id)));
        }),
    ];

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
    public IReadOnlyList<Fact> Reports => _navigation.Selected is not { } id ? [] :
    [
        .. _live.Intel.Reports.Where(report => report.Places.Any(place => place.System == id)).Reverse()
            .Select(report => new Fact($"{report.Time.ToLocalTime().ToString("t", Strings.Culture)} · {IntelViewModel.StateOf(report)}", string.Join("\n", report.Messages.Select(message => message.Text)))),
    ];

    public bool HasReports => Reports.Count > 0;

    private SolarSystem? System => _navigation.Selected is { } id ? _maps.Data.Find(id) : null;

    public static string InvasionText(InvasionOutcome outcome) => outcome switch
    {
        InvasionOutcome.EdencomFortress => Strings.InvasionEdencomFortress,
        InvasionOutcome.EdencomMinorVictory => Strings.InvasionEdencomMinorVictory,
        InvasionOutcome.TriglavianMinorVictory => Strings.InvasionTriglavianMinorVictory,
        _ => "",
    };

    [RelayCommand]
    private void ShowRegion() => _navigation.ShowRegion(System!.Region);

    [RelayCommand]
    private void ShowConstellation() => _navigation.ShowConstellation(System!.Constellation);

    private IEnumerable<Fact> FactsOf(SolarSystem system)
    {
        var region = _maps.Data[system.Region];
        yield return new(Strings.Security, Strings.Format(Strings.SecurityValue, system.Security.ToShortText(), system.Security.ToExactText(), system.Security.Class switch
        {
            SecurityClass.High => Strings.SecurityHigh,
            SecurityClass.Low => Strings.SecurityLow,
            _ => Strings.SecurityNull,
        }));
        yield return new(Strings.Constellation, Text(_maps.Data[system.Constellation].Name));
        yield return new(Strings.Region, Text(region.Name));
        if (region.Faction is { } faction)
        {
            yield return new(Strings.Faction, Text(faction));
        }

        yield return new(Strings.Stations, system.NpcStations.ToString(CultureInfo.CurrentCulture));
        yield return new(Strings.Radius, Strings.Format(Strings.RadiusValue, system.RadiusAu));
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

    private IEnumerable<Fact> NewsOf(SolarSystem system)
    {
        var now = _situation.Moment;
        if (_scans.Signatures.Of(system.Id).Signatures is { IsEmpty: false } signatures)
        {
            yield return new(Strings.PanelSignatures, Strings.Format(Strings.SignaturesCount, signatures.Length, signatures.Count(signature => signature.Kind == SignatureKind.Wormhole)));
        }

        foreach (var (label, text) in _travel.Routes.Ways(system.Id, _maps, _live.Now, _travel.Routes.Traveller))
        {
            yield return new(label, text);
        }

        if (_world.Activity is { } activity)
        {
            var hour = activity[system.Id];
            yield return new(Strings.LastHour, string.Join('\n', new[]
            {
                Strings.Format(Strings.JumpsCount, hour.Jumps.ToString("N0", Strings.Culture)),
                Strings.Format(Strings.ShipsAndPods, hour.ShipKills, hour.PodKills),
                Strings.Format(Strings.NpcKillsCount, hour.NpcKills.ToString("N0", Strings.Culture)) + (_world.NpcChange?.GetValueOrDefault(system.Id) is { } change ? $" ({WorldText.Signed(change)})" : ""),
            }));
        }

        if (_situation.Kills.Systems.TryGetValue(system.Id, out var kills))
        {
            yield return new(Strings.LensIntel, $"{Strings.Format(Strings.ShipsAndPods, kills.Ships, kills.Pods)} · {kills.Last.ToLocalTime().ToString("t", Strings.Culture)}");
        }

        foreach (var camp in _situation.Kills.Camps.Where(camp => camp.System == system.Id))
        {
            string dangers = WorldText.Dangers(camp);
            yield return new(Strings.PossibleCamp, $"{_maps.Name(camp.Gate)}: {Strings.Format(Strings.CampSays, camp.Victims, camp.Pilots)}{(dangers.Length > 0 ? $" · {dangers}" : "")}");
        }

        if (_world.Sovereignty?.Find(system.Id) is { } claim)
        {
            if (WorldText.Owner(claim, _maps, _world) is { } owner)
            {
                yield return new(Strings.GroundOwner, owner + (claim.IsCapital ? $"\n{Strings.OwnerCapital}" : ""));
            }

            if (claim.Alliance is not null && StandingsOf(claim) is { Length: > 0 } standings)
            {
                yield return new(Strings.GroundStandings, standings);
            }

            if (claim.Defence is { } defence)
            {
                yield return new(Strings.Defence, $"{defence.ToString("0.0", Strings.Culture)}\n{Strings.Format(Strings.DefenceLevels, claim.Strategic, claim.Military, claim.Industrial)}");
            }

            if (WorldText.Timer(claim, now) is { } timer)
            {
                yield return new(Strings.Vulnerable, timer);
            }
        }

        foreach (var campaign in (_world.Campaigns?.Campaigns ?? []).Where(campaign => campaign.System == system.Id))
        {
            yield return new(Strings.Campaign, $"{WorldText.Of(campaign.Kind)}\n{WorldText.State(campaign, now)}");
        }

        if (_world.War?.Systems.GetValueOrDefault(system.Id) is { } war)
        {
            yield return new(Strings.LensWar, $"{_maps.Name(war.Occupier)} · {(war.Contest == Core.Factions.Contest.Vulnerable ? Strings.WarVulnerable : WorldText.Of(war.Position))}\n{Strings.Format(Strings.WarProgress, WorldText.Percent(war.Progress))}");
        }

        foreach (var incursion in (_world.Incursions?.Incursions ?? []).Where(incursion => incursion.Systems.Contains(system.Id)))
        {
            yield return new(Strings.Incursions, $"{WorldText.Of(incursion.State)} · {Strings.Format(Strings.IncursionInfluence, WorldText.Percent(incursion.Influence))}\n{Strings.Format(Strings.IncursionStaging, _maps.Name(incursion.Staging))}");
        }

        foreach (var effect in _world.Storms?.Effects.GetValueOrDefault(system.Id, []) ?? [])
        {
            yield return new(Strings.Storm, $"{WorldText.Of(effect.Storm.Kind)}\n{(effect.Jumps == 0 ? Strings.StormCenter : Strings.Format(effect.IsStrong ? Strings.StormStrong : Strings.StormWeak, _maps.Name(effect.Storm.Center), effect.Jumps))}");
        }

        if (_world.Hubs.Of(system.Id) is { IsEmpty: false } upgrades)
        {
            yield return new(Strings.LensUpgrades, string.Join('\n', upgrades.Select(WorldText.Of)));
        }

        foreach (var insurgency in (_world.Insurgencies?.Insurgencies ?? []).SelectMany(insurgency => insurgency.Systems.Where(place => place.System == system.Id).Select(place => (insurgency.Pirates, Place: place))))
        {
            yield return new(Strings.Insurgencies, $"{_maps.Name(insurgency.Pirates)}\n{Strings.Format(Strings.CorruptionAndSuppression, WorldText.Percent(insurgency.Place.Corruption / 100), insurgency.Place.CorruptionStage, WorldText.Percent(insurgency.Place.Suppression / 100), insurgency.Place.SuppressionStage)}");
        }
    }

    private string Text(LocalizedName name) => name.In(_maps.Language);
}

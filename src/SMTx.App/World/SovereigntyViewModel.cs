using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Alerts;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Core.Sovereignty;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>Where the listed fights are.</summary>
/// <param name="IsOnMap">In the region on the map, whichever that is.</param>
/// <param name="Id">In this region. Null for all.</param>
public readonly record struct TimerRegion(bool IsOnMap, RegionId? Id);

/// <summary>Who holds the region on the map, and the fights over sovereignty: a summary, and a tab for each.</summary>
public sealed partial class SovereigntyViewModel : PanelViewModel
{
    private const int SecondsBetweenLooks = 10;

    /// <summary>How many owners the overview has.</summary>
    private const int MostInOverview = 5;

    /// <summary>How many timers the overview has, whatever the room.</summary>
    private const int FewestNext = 3, MostNext = 12;

    private readonly WorldData _world;
    private readonly MapWorkspace _maps;
    private readonly Navigation _navigation;
    private readonly Situation _situation;
    private readonly SettingsService _settings;
    private readonly ISystemServices _services;
    private RegionId? _region;
    private int _untilLook;

    // Every fight there is, whatever the filters leave out.
    private IReadOnlyList<TimerItem> _all = [];

    // Filters last until the app ends. Only the one for the region on the map is saved, as an option.
    private RegionId? _onlyRegion;
    private CampaignKind? _onlyStructure;
    private AllianceId? _onlyDefender;
    private int? _onlyHours;
    private StandingLevel? _onlyStanding;

    private readonly Dictionary<RegionId, int> _systems;
    private (RegionId? Region, SovereigntyMap? Map) _claimsOf;
    private IReadOnlyList<IReadOnlyList<SystemClaim>> _claims = [];
    private long? _selected;
    private bool _isChangingOwners;
    private int _nextCount = MostInOverview;

    public SovereigntyViewModel(string id, LiveData live, WorldData world, Situation situation, MapWorkspace maps, Navigation navigation, SettingsService settings, ISystemServices services)
        : base(id)
    {
        (_world, _situation, _maps, _navigation, _settings, _services) = (world, situation, maps, navigation, settings, services);
        Orders =
        [
            new(TimerOrder.Soonest, Strings.SortSoonest), new(TimerOrder.Latest, Strings.SortLatest), new(TimerOrder.Region, Strings.SortRegion),
            new(TimerOrder.Defender, Strings.SortDefender), new(TimerOrder.Structure, Strings.SortStructure),
        ];
        Times = [new(null, Strings.AnyTime), .. new[] { 1, 6, 24 }.Select(hours => new Choice<int?>(hours, Strings.Format(Strings.WithinHours, hours)))];
        OwnerOrders =
        [
            new(OwnerOrder.MostSystems, Strings.SortMostSystems), new(OwnerOrder.FewestSystems, Strings.SortFewestSystems), new(OwnerOrder.Name, Strings.SortOwnerName),
            new(OwnerOrder.Standings, Strings.SortStandings),
        ];
        StandingChoices = [new(null, Strings.AnyStanding), .. Enum.GetValues<StandingLevel>().Reverse().Select(level => new Choice<StandingLevel?>(level, WorldText.Of(level)))];
        _systems = maps.Data.Systems.CountBy(system => system.Region).ToDictionary();
        MakeChoices();
        situation.StandingsChanged += Refresh;
        world.Changed += OnWorldChanged;
        live.Ticked += OnTicked;
        settings.Changed += OnSettingsChanged;
        OnDispose(() =>
        {
            situation.StandingsChanged -= Refresh;
            world.Changed -= OnWorldChanged;
            live.Ticked -= OnTicked;
            settings.Changed -= OnSettingsChanged;
            maps.HighlightOwner(null);
        });

        void OnWorldChanged(WorldParts parts)
        {
            if ((parts & (WorldParts.Campaigns | WorldParts.Sovereignty | WorldParts.Names)) != 0)
            {
                Refresh();
            }
        }

        void OnSettingsChanged(AppSettings before)
        {
            if (before.World?.FightsInRegion != settings.Current.World?.FightsInRegion)
            {
                OnPropertyChanged(nameof(Region));
                OnPropertyChanged(nameof(HasFilters));
                Refresh();
            }
        }

        void OnTicked()
        {
            if (--_untilLook <= 0 || RegionInView != _region)
            {
                Refresh();
            }
            else if (IsShown)
            {
                TellTime();
            }
        }
    }

    public static PanelInfo Info(LiveData live, WorldData world, Situation situation, MapWorkspace maps, Navigation navigation, SettingsService settings, ISystemServices services) => new(
        "sovereignty", () => Strings.PanelSovereignty, Icons.Sovereignty, id => new SovereigntyViewModel(id, live, world, situation, maps, navigation, settings, services));

    /// <summary>The part on show. All parts are always up to date, so another one asks for nothing.</summary>
    public SovereigntyTab Tab
    {
        get => Saved.Tab;
        set
        {
            if (value != Tab)
            {
                _settings.Change(s => s with { Sovereignty = Saved with { Tab = value } });
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsOverview));
                OnPropertyChanged(nameof(IsOwnership));
                OnPropertyChanged(nameof(IsTimers));
            }
        }
    }

    // For the three buttons. One that goes up says nothing: the one that goes down does.
    public bool IsOverview
    {
        get => Tab == SovereigntyTab.Overview;
        set => Tab = value ? SovereigntyTab.Overview : Tab;
    }

    public bool IsOwnership
    {
        get => Tab == SovereigntyTab.Ownership;
        set => Tab = value ? SovereigntyTab.Ownership : Tab;
    }

    public bool IsTimers
    {
        get => Tab == SovereigntyTab.Timers;
        set => Tab = value ? SovereigntyTab.Timers : Tab;
    }

    /// <summary>The fights that the filters let through, in the chosen order.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<TimerItem> Items { get; private set; } = [];

    /// <summary>Why there are no fights to see. Null if there are.</summary>
    [ObservableProperty]
    public partial string? Empty { get; private set; }

    /// <summary>The first few fights, for the overview. Of the filters only the option for the region on the map counts.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<TimerItem> NextTimers { get; private set; } = [];

    [ObservableProperty]
    public partial string? NoNextTimers { get; private set; }

    [ObservableProperty]
    public partial string AllTimersText { get; private set; } = "";

    /// <summary>The region on the map. Null while the map shows several.</summary>
    [ObservableProperty]
    public partial string? RegionName { get; private set; }

    /// <summary>Everybody who holds something in the region on the map, those with the most first. Empty while the map shows several regions.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOwners), nameof(AllOwnersText), nameof(AllianceText))]
    public partial IReadOnlyList<OwnerItem> Owners { get; private set; } = [];

    /// <summary>Those that the filter lets through, in the chosen order.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OwnerItem> ShownOwners { get; private set; } = [];

    /// <summary>Some standings are known, so there is something to filter by.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOwnerFilter))]
    public partial bool HasStandings { get; private set; }

    /// <summary>Why nobody is listed. Null if somebody is, or if nobody holds anything.</summary>
    [ObservableProperty]
    public partial string? NoOwners { get; private set; }

    /// <summary>That the filter leaves out everybody. Null if it does not.</summary>
    [ObservableProperty]
    public partial string? AllOwnersHidden { get; private set; }

    /// <summary>How many systems have no known owner: nobody holds them, or the server does not say. Null if there are none.</summary>
    [ObservableProperty]
    public partial string? Unclaimed { get; private set; }

    /// <summary>Whose standings these are. Null if there are none.</summary>
    [ObservableProperty]
    public partial string? Whose { get; private set; }

    [ObservableProperty]
    public partial string OwnersTitle { get; private set; } = "";

    public bool HasOwners => Owners.Count > 0;

    /// <summary>Those with the most, for the overview. They are the same ones as in <see cref="Owners"/>.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OwnerItem> TopOwners { get; private set; } = [];

    /// <summary>How many systems of the region have a known owner.</summary>
    [ObservableProperty]
    public partial string HeldText { get; private set; } = "";

    public string AllOwnersText => Strings.Format(Strings.ShowAllCount, Owners.Count);

    /// <summary>Factions are no alliances.</summary>
    public string AllianceText => Strings.Format(Strings.AllianceCount, Owners.Count(owner => owner.HasOpen));

    /// <summary>All systems of the region, also those that nobody holds.</summary>
    [ObservableProperty]
    public partial string SystemText { get; private set; } = "";

    public IReadOnlyList<Choice<OwnerOrder>> OwnerOrders { get; }

    public Choice<OwnerOrder> OwnersBy
    {
        get => OwnerOrders.FirstOrDefault(choice => choice.Value == Saved.Owners) ?? OwnerOrders[0];
        set
        {
            if (value is not null && value.Value != Saved.Owners)
            {
                _settings.Change(s => s with { Sovereignty = Saved with { Owners = value.Value } });
                OnPropertyChanged();
                FilterOwners();
            }
        }
    }

    public IReadOnlyList<Choice<StandingLevel?>> StandingChoices { get; }

    public Choice<StandingLevel?> OnlyStanding
    {
        get => StandingChoices.FirstOrDefault(choice => choice.Value == _onlyStanding) ?? StandingChoices[0];
        set
        {
            if (value is not null && value.Value != _onlyStanding)
            {
                _onlyStanding = value.Value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasOwnerFilter));
                FilterOwners();
            }
        }
    }

    public bool HasOwnerFilter => HasStandings && _onlyStanding is not null;

    /// <summary>The owner that stands out where the maps show owners. It stays the same one when the list changes.</summary>
    public OwnerItem? SelectedOwner
    {
        get => ShownOwners.FirstOrDefault(owner => owner.Facts.Id == _selected);
        set
        {
            // A list says null for a moment when it gets other rows.
            if (!_isChangingOwners && value?.Facts.Id != _selected)
            {
                Select(value?.Facts.Id);
            }
        }
    }

    /// <summary>The same one in the overview. Null too if they are not among the first.</summary>
    public OwnerItem? SelectedTopOwner
    {
        get => TopOwners.FirstOrDefault(owner => owner.Facts.Id == _selected);
        set
        {
            if (value != SelectedTopOwner)
            {
                SelectedOwner = value;
            }
        }
    }

    /// <summary>How many timers there is room for in the overview. The view knows.</summary>
    public int NextCount
    {
        get => _nextCount;
        set
        {
            int count = Math.Clamp(value, FewestNext, MostNext);
            if (count != _nextCount)
            {
                _nextCount = count;
                Filter();
            }
        }
    }

    public IReadOnlyList<Choice<TimerOrder>> Orders { get; }

    public Choice<TimerOrder> Order
    {
        get => Orders.FirstOrDefault(choice => choice.Value == Saved.Order) ?? Orders[0];
        set
        {
            if (value is not null && value.Value != Saved.Order)
            {
                _settings.Change(s => s with { Sovereignty = Saved with { Order = value.Value } });
                OnPropertyChanged();
                Filter();
            }
        }
    }

    // What there is to choose from comes from the fights. A list says null for a moment when its choices change.
    [ObservableProperty]
    public partial IReadOnlyList<Choice<TimerRegion>> Regions { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<Choice<CampaignKind?>> Structures { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<Choice<AllianceId?>> Defenders { get; private set; } = [];

    public IReadOnlyList<Choice<int?>> Times { get; }

    public Choice<TimerRegion> Region
    {
        get => Regions.FirstOrDefault(choice => choice.Value == (IsRegionOnly ? new(true, null) : new(false, _onlyRegion))) ?? Regions[0];
        set
        {
            if (value is not null && value != Region)
            {
                _onlyRegion = value.Value.Id;
                SetRegionOnly(value.Value.IsOnMap);
                TellFilters();
            }
        }
    }

    public Choice<CampaignKind?> Structure
    {
        get => Structures.FirstOrDefault(choice => choice.Value == _onlyStructure) ?? Structures[0];
        set
        {
            if (value is not null && value.Value != _onlyStructure)
            {
                _onlyStructure = value.Value;
                TellFilters();
            }
        }
    }

    public Choice<AllianceId?> Defender
    {
        get => Defenders.FirstOrDefault(choice => choice.Value == _onlyDefender) ?? Defenders[0];
        set
        {
            if (value is not null && value.Value != _onlyDefender)
            {
                _onlyDefender = value.Value;
                TellFilters();
            }
        }
    }

    /// <summary>Fights that start soon enough. Those that run always are.</summary>
    public Choice<int?> Time
    {
        get => Times.FirstOrDefault(choice => choice.Value == _onlyHours) ?? Times[0];
        set
        {
            if (value is not null && value.Value != _onlyHours)
            {
                _onlyHours = value.Value;
                TellFilters();
            }
        }
    }

    public bool HasFilters => IsRegionOnly || HasOwnFilters;

    private bool HasOwnFilters => (!IsRegionOnly && _onlyRegion is not null) || _onlyStructure is not null || _onlyDefender is not null || _onlyHours is not null;

    private SovereigntySettings Saved => _settings.Current.Sovereignty ?? new();

    private bool IsRegionOnly => _settings.Current.World?.FightsInRegion == true;

    private RegionId? RegionInView => _maps.Map(_maps.Active) is var map ? map.Scene.Region ?? map.RegionInView : null;

    protected override void OnShown()
    {
        Refresh();
        _maps.HighlightOwner(_selected);
    }

    // Nobody could tell then why somebody stands out, or change it.
    protected override void OnHidden() => _maps.HighlightOwner(null);

    protected override IDisposable? Lease() => _world.Use(WorldParts.Campaigns | WorldParts.Sovereignty | WorldParts.Standings);

    [RelayCommand]
    private void OpenOptions() => _navigation.ShowOptions(SovereigntyOptionsViewModel.PanelId);

    [RelayCommand]
    private void ShowOwnership() => Tab = SovereigntyTab.Ownership;

    /// <summary>All of them, so without filters that the player may have forgotten.</summary>
    [RelayCommand]
    private void ShowTimers()
    {
        (_onlyRegion, _onlyStructure, _onlyDefender, _onlyHours) = (null, null, null, null);
        TellFilters();
        Tab = SovereigntyTab.Timers;
    }

    [RelayCommand]
    private void ClearFilters()
    {
        (_onlyRegion, _onlyStructure, _onlyDefender, _onlyHours) = (null, null, null, null);
        SetRegionOnly(false);
        TellFilters();
    }

    private static int CompareText(string one, string other) => string.Compare(one, other, Strings.Culture, System.Globalization.CompareOptions.IgnoreCase);

    /// <summary>The old list if it says the same, so that nobody draws it again.</summary>
    private static IReadOnlyList<T> Keep<T>(IReadOnlyList<T> before, IReadOnlyList<T> now) => before.SequenceEqual(now) ? before : now;

    private void SetRegionOnly(bool value)
    {
        if (value != IsRegionOnly)
        {
            _settings.Change(s => s with { World = (s.World ?? new()) with { FightsInRegion = value } });
        }
    }

    private void TellFilters()
    {
        OnPropertyChanged(nameof(Region));
        OnPropertyChanged(nameof(Structure));
        OnPropertyChanged(nameof(Defender));
        OnPropertyChanged(nameof(Time));
        OnPropertyChanged(nameof(HasFilters));
        Filter();
    }

    private void Refresh()
    {
        _untilLook = SecondsBetweenLooks;
        if (!IsShown)
        {
            return;
        }

        _region = RegionInView;
        var before = _all.ToDictionary(timer => timer.Facts);
        _all =
        [
            .. (_world.Campaigns?.Campaigns ?? []).OrderBy(campaign => campaign.Start).ThenBy(campaign => campaign.Id).Select(FactsOf)
                .Select(facts => before.GetValueOrDefault(facts) ?? new TimerItem(facts, new RelayCommand(() => _navigation.ShowSystem(facts.Campaign.System)), _world.Now)),
        ];
        TellTime();
        MakeChoices();
        Filter();
        RefreshOwners();
    }

    private void TellTime()
    {
        var now = _world.Now;
        foreach (var timer in _all)
        {
            timer.Update(now);
        }
    }

    private TimerFacts FactsOf(Campaign campaign) => new(
        campaign, _maps.Name(campaign.System), WorldText.Of(campaign.Kind), RegionOf(campaign) is { } region ? NameOf(region) : "",
        campaign.Defender is { } alliance ? _world.NameOf(alliance) ?? Strings.UnknownName : Strings.UnknownName);

    private RegionId? RegionOf(Campaign campaign) => _maps.Data.Find(campaign.System)?.Region;

    private string NameOf(RegionId region) => _maps.Data[region].Name.In(_maps.Language);

    /// <summary>What the filters offer: what there are fights about, and what is chosen.</summary>
    private void MakeChoices()
    {
        var fights = _all.Select(timer => timer.Facts.Campaign).ToList();
        var regions = Keep(Regions,
        [
            new(new(false, null), Strings.AnyRegion), new(new(true, null), Strings.KillsInRegion),
            .. Sorted(fights.Select(RegionOf).Append(_onlyRegion).OfType<RegionId>().Distinct().Select(region => new Choice<TimerRegion>(new(false, region), NameOf(region)))),
        ]);
        var structures = Keep(Structures,
            [new(null, Strings.AnyStructure), .. Sorted(fights.Select(fight => (CampaignKind?)fight.Kind).Append(_onlyStructure).OfType<CampaignKind>().Distinct().Select(kind => new Choice<CampaignKind?>(kind, WorldText.Of(kind))))]);
        var defenders = Keep(Defenders,
            [new(null, Strings.AnyDefender), .. Sorted(fights.Select(fight => fight.Defender).Append(_onlyDefender).OfType<AllianceId>().Distinct().Select(alliance => new Choice<AllianceId?>(alliance, _world.NameOf(alliance) ?? Strings.UnknownName)))]);
        bool isSame = regions == Regions && structures == Structures && defenders == Defenders;
        (Regions, Structures, Defenders) = (regions, structures, defenders);
        if (!isSame)
        {
            OnPropertyChanged(nameof(Region));
            OnPropertyChanged(nameof(Structure));
            OnPropertyChanged(nameof(Defender));
        }

        static IEnumerable<Choice<T>> Sorted<T>(IEnumerable<Choice<T>> choices) => choices.Order(Comparer<Choice<T>>.Create((one, other) => CompareText(one.Name, other.Name)));
    }

    private void Filter()
    {
        var now = _world.Now;
        List<TimerItem> here = [.. _all.Where(timer => !IsRegionOnly || _region is not { } region || RegionOf(timer.Facts.Campaign) == region)];
        NextTimers = Keep(NextTimers, [.. here.Take(NextCount)]);
        AllTimersText = Strings.Format(Strings.ShowAllCount, here.Count);
        NoNextTimers = WhyNone(here.Count, hasOwnFilters: false);

        // Sorting keeps the order of those that are equal, and they come with the soonest first.
        var shown = here.Where(timer => timer.Facts.Campaign is var fight
            && (IsRegionOnly || _onlyRegion is null || RegionOf(fight) == _onlyRegion)
            && (_onlyStructure is null || fight.Kind == _onlyStructure)
            && (_onlyDefender is null || fight.Defender == _onlyDefender)
            && (_onlyHours is not { } hours || fight.Start - now <= TimeSpan.FromHours(hours)));
        Items = Keep(Items, [.. Order.Value switch
        {
            TimerOrder.Latest => shown.OrderByDescending(timer => timer.Facts.Campaign.Start),
            TimerOrder.Region => ByText(shown, facts => facts.Region),
            TimerOrder.Defender => ByText(shown, facts => facts.Defender),
            TimerOrder.Structure => ByText(shown, facts => facts.Structure),
            _ => shown,
        }]);
        Empty = WhyNone(Items.Count, HasOwnFilters);

        static IEnumerable<TimerItem> ByText(IEnumerable<TimerItem> timers, Func<TimerFacts, string> text) =>
            timers.OrderBy(timer => text(timer.Facts), Comparer<string>.Create(CompareText));
    }

    private string? WhyNone(int count, bool hasOwnFilters) => count > 0 ? null
        : !_world.HasInternet ? Strings.LensNoInternet
        : _world.Campaigns is null ? Strings.LensWaiting
        : _all.Count == 0 ? Strings.NoCampaigns
        : hasOwnFilters ? Strings.TimersAllHidden
        : Strings.FightsElsewhere;

    private void RefreshOwners()
    {
        Whose = WorldText.Whose(_situation) ?? (_situation is { Judge: { } judge, Standings: not null } ? Strings.Format(Strings.StandingsOf, judge) : null);
        if (_region is not { } region)
        {
            (RegionName, OwnersTitle, SystemText, HeldText, Unclaimed) = (null, "", "", "", null);
            ShowOwners([]);
            return;
        }

        RegionName = NameOf(region);
        OwnersTitle = Strings.Format(Strings.OwnersOf, RegionName);
        int systems = _systems[region];
        SystemText = Strings.Format(Strings.SystemCount, systems);
        if (_claimsOf != (region, _world.Sovereignty))
        {
            _claimsOf = (region, _world.Sovereignty);
            _claims =
            [
                .. (_world.Sovereignty?.Claims.Values ?? []).Where(claim => (claim.Alliance is not null || claim.Faction is not null) && _maps.Data.Find(claim.System)?.Region == region)
                    .GroupBy(claim => (claim.Alliance, claim.Faction)).OrderByDescending(owner => owner.Count()).ThenBy(owner => owner.Key.Alliance?.Value ?? 0).Select(owner => owner.ToList()),
            ];
        }

        int free = systems - _claims.Sum(owner => owner.Count);
        HeldText = Strings.Format(Strings.SystemsHeld, systems - free, systems);
        Unclaimed = _world.Sovereignty is not null && free > 0 ? Strings.Format(Strings.SystemsUnclaimed, free, WorldText.Percent((double)free / systems)) : null;
        var before = Owners.ToDictionary(owner => owner.Facts);
        ShowOwners([.. _claims.Select(owner => Make(owner, systems, before))]);
    }

    private void ShowOwners(IReadOnlyList<OwnerItem> owners)
    {
        Owners = Keep(Owners, owners);
        _isChangingOwners = true;
        TopOwners = Keep(TopOwners, [.. Owners.Take(MostInOverview)]);
        _isChangingOwners = false;
        OnPropertyChanged(nameof(SelectedTopOwner));
        HasStandings = Owners.Any(owner => owner.Facts.Level is not null);
        FilterOwners();

        // Whoever is not in this region does not stand out on the map either.
        if (_selected is not null && Owners.All(owner => owner.Facts.Id != _selected))
        {
            Select(null);
        }
    }

    private void FilterOwners()
    {
        var shown = Owners.Where(owner => !HasOwnerFilter || owner.Facts.Level == _onlyStanding);
        var sorted = Keep(ShownOwners, [.. OwnersBy.Value switch
        {
            OwnerOrder.FewestSystems => shown.OrderBy(owner => owner.Facts.Count),
            OwnerOrder.Name => shown.OrderBy(owner => owner.Facts.Name, Comparer<string>.Create(CompareText)),
            OwnerOrder.Standings => shown.OrderByDescending(owner => owner.Facts.Level is null ? double.NegativeInfinity : owner.Facts.Standing ?? 0),
            _ => shown,
        }]);
        if (sorted != ShownOwners)
        {
            _isChangingOwners = true;
            ShownOwners = sorted;
            _isChangingOwners = false;
            OnPropertyChanged(nameof(SelectedOwner));
        }

        NoOwners = _region is null ? Strings.OwnersNoRegion
            : _world.Sovereignty is null ? _world.HasInternet ? Strings.LensWaiting : Strings.LensNoInternet
            : null;
        AllOwnersHidden = Owners.Count > 0 && ShownOwners.Count == 0 ? Strings.OwnersAllHidden : null;
    }

    private void Select(long? owner)
    {
        _selected = owner;
        OnPropertyChanged(nameof(SelectedOwner));
        OnPropertyChanged(nameof(SelectedTopOwner));
        _maps.HighlightOwner(owner);
    }

    /// <summary>Makes sure that the map shows it, or ends it if it does so already.</summary>
    private void ToggleHighlight(long owner)
    {
        if (_selected == owner && _maps.PickedOwner is null && _maps.LookOf(_maps.Active).Ground == GroundKind.Owner)
        {
            Select(null);
            return;
        }

        Select(owner);
        _maps.HighlightOwner(owner, show: true);
    }

    private OwnerItem Make(IReadOnlyList<SystemClaim> claims, int systems, Dictionary<OwnerFacts, OwnerItem> before)
    {
        // The capital, or else the system that comes first by name.
        var first = claims.FirstOrDefault(claim => claim.IsCapital) ?? claims.MinBy(claim => _maps.Name(claim.System), StringComparer.Ordinal)!;
        long owner = first.Alliance?.Value ?? first.Faction!.Value.Value;
        var standings = first.Alliance is null ? null : _situation.Standings;
        double? standing = standings?.Of(first.Alliance, null);
        string others = first.Alliance is null ? "" : WorldText.Disagreeing(_situation, first.Alliance, null);
        var facts = new OwnerFacts(
            owner, WorldText.Owner(first, _maps, _world) ?? Strings.UnknownName, first.Alliance is { } id ? _world.TickerOf(id) : null, LensColours.OfOwner(owner), claims.Count, (double)claims.Count / systems,
            standing, standings is null ? null : Standings.LevelOf(standing), others.Length > 0 ? others : null);

        // The capital can move while the rest stays the same.
        var item = before.GetValueOrDefault(facts) is { } same && same.System == first.System ? same : new OwnerItem(facts, first.System)
        {
            Show = new RelayCommand(() => _navigation.ShowSystem(first.System)),
            Highlight = new RelayCommand(() => ToggleHighlight(owner)),
            Pick = new RelayCommand(() => _maps.PickOwner(owner)),
            Open = first.Alliance is { } alliance ? new AsyncRelayCommand(() => _services.OpenAsync(new Uri($"https://zkillboard.com/alliance/{alliance.Value}/"))) : null,
        };
        item.Logo = first.Alliance is { } holder ? _world.LogoOf(holder) : _world.LogoOf(first.Faction!.Value);
        return item;
    }
}

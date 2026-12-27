using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Alerts;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Factions;
using SMTx.Core.Maps;
using SMTx.Core.Universe;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>Where EVE itself makes trouble: incursions, insurgencies, storms and faction warfare. A summary with what is near, and a tab for each.</summary>
public sealed partial class ConflictsViewModel : PanelViewModel
{
    private const WorldParts Parts = WorldParts.Incursions | WorldParts.Insurgencies | WorldParts.War | WorldParts.Storms;
    private const int LastStage = 5;
    private const string Unknown = "–";

    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly MapWorkspace _maps;
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;
    private SystemId? _place;

    // Everything there is, whatever the filters leave out.
    private IReadOnlyList<StormItem> _storms = [];
    private IReadOnlyList<ContestedItem> _contested = [];

    // Filters last until the app ends.
    private RegionId? _onlyRegion;
    private StormKind? _onlyKind;
    private FactionId? _onlyFaction;

    // What the map showed before something here was highlighted on it.
    private (string Map, MapLook Look)? _before;

    public ConflictsViewModel(string id, LiveData live, WorldData world, MapWorkspace maps, Navigation navigation, SettingsService settings, SystemActions actions)
        : base(id)
    {
        (_live, _world, _maps, _navigation, _settings, Actions) = (live, world, maps, navigation, settings, actions);
        Tabs =
        [
            new(ConflictTab.Overview, Strings.TabOverview), new(ConflictTab.Incursions, Strings.TabIncursions), new(ConflictTab.Insurgencies, Strings.TabInsurgencies),
            new(ConflictTab.Storms, Strings.TabStorms), new(ConflictTab.War, Strings.LensWar),
        ];
        Areas =
        [
            new(NearbyArea.All, Strings.NearbyAll), new(NearbyArea.Region, Strings.NearbyRegion),
            new(NearbyArea.FiveJumps, Strings.Format(Strings.WithinJumps, 5)), new(NearbyArea.TenJumps, Strings.Format(Strings.WithinJumps, 10)),
        ];
        StormOrders =
        [
            new(StormOrder.Longest, Strings.SortLongestThere), new(StormOrder.Newest, Strings.SortNewestThere), new(StormOrder.System, Strings.SortSystem),
            new(StormOrder.Region, Strings.SortRegion), new(StormOrder.Kind, Strings.SortKind),
        ];
        ContestedOrders =
        [
            new(ContestedOrder.MostContested, Strings.SortMostContested), new(ContestedOrder.LeastContested, Strings.SortLeastContested),
            new(ContestedOrder.System, Strings.SortSystem), new(ContestedOrder.Faction, Strings.SortFaction),
        ];
        StormKinds = [new(null, Strings.AnyKind), .. Enum.GetValues<StormKind>().Select(kind => new Choice<StormKind?>(kind, WorldText.NameOf(kind)))];
        MakeStormChoices();
        MakeFactionChoices();
        world.Changed += Refresh;
        live.CharactersChanged += OnCharactersChanged;
        live.Ticked += OnTicked;
        navigation.SelectionChanged += OnSelectionChanged;
        maps.LookChosen += OnLookChanged;
        maps.LooksReplaced += OnLookChanged;
        OnDispose(() =>
        {
            world.Changed -= Refresh;
            live.CharactersChanged -= OnCharactersChanged;
            live.Ticked -= OnTicked;
            navigation.SelectionChanged -= OnSelectionChanged;
            maps.LookChosen -= OnLookChanged;
            maps.LooksReplaced -= OnLookChanged;
        });

        void OnCharactersChanged()
        {
            if (IsShown && _live.ActiveCharacter?.System != _place)
            {
                TellDistances();
                FilterNearby();
            }
        }

        void OnTicked()
        {
            if (IsShown)
            {
                TellTime();
            }
        }

        void OnSelectionChanged()
        {
            OnPropertyChanged(nameof(SelectedSystem));
            OnPropertyChanged(nameof(SelectedStorm));
        }

        void OnLookChanged() => OnPropertyChanged(nameof(IsHighlighted));
    }

    public static PanelInfo Info(LiveData live, WorldData world, MapWorkspace maps, Navigation navigation, SettingsService settings, SystemActions actions) => new(
        "conflicts", () => Strings.PanelConflicts, Icons.Conflicts, id => new ConflictsViewModel(id, live, world, maps, navigation, settings, actions));

    /// <summary>What can be done with the selected system.</summary>
    public SystemActions Actions { get; }

    /// <summary>The system that every panel has selected. A click on a conflict selects one.</summary>
    public SystemId? SelectedSystem
    {
        get => _navigation.Selected;
        set => _navigation.Select(value);
    }

    public IReadOnlyList<Choice<ConflictTab>> Tabs { get; }

    /// <summary>The same as <see cref="Tab"/>, for the list that narrow panels have instead of tabs.</summary>
    public Choice<ConflictTab> TabChoice
    {
        get => Tabs.FirstOrDefault(choice => choice.Value == Tab) ?? Tabs[0];
        set => Tab = value?.Value ?? Tab;
    }

    /// <summary>The part on show. All parts are always up to date, so another one asks for nothing.</summary>
    public ConflictTab Tab
    {
        get => Saved.Tab;
        set
        {
            if (value != Tab)
            {
                Save(Saved with { Tab = value });
                foreach (string name in new[] { nameof(Tab), nameof(TabChoice), nameof(IsOverview), nameof(IsIncursions), nameof(IsInsurgencies), nameof(IsStorms), nameof(IsWar), nameof(IsHighlighted) })
                {
                    OnPropertyChanged(name);
                }
            }
        }
    }

    // For the five buttons. One that goes up says nothing: the one that goes down does.
    public bool IsOverview
    {
        get => Tab == ConflictTab.Overview;
        set => Tab = value ? ConflictTab.Overview : Tab;
    }

    public bool IsIncursions
    {
        get => Tab == ConflictTab.Incursions;
        set => Tab = value ? ConflictTab.Incursions : Tab;
    }

    public bool IsInsurgencies
    {
        get => Tab == ConflictTab.Insurgencies;
        set => Tab = value ? ConflictTab.Insurgencies : Tab;
    }

    public bool IsStorms
    {
        get => Tab == ConflictTab.Storms;
        set => Tab = value ? ConflictTab.Storms : Tab;
    }

    public bool IsWar
    {
        get => Tab == ConflictTab.War;
        set => Tab = value ? ConflictTab.War : Tab;
    }

    /// <summary>One for each kind of conflict.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ConflictSummary> Summaries { get; private set; } = [];

    /// <summary>Conflicts of every kind around the active character, the nearest first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ConflictItem> Nearby { get; private set; } = [];

    [ObservableProperty]
    public partial string? NoNearby { get; private set; }

    /// <summary>Somebody knows where the active character is, so there is something to filter by.</summary>
    [ObservableProperty]
    public partial bool HasPlace { get; private set; }

    public IReadOnlyList<Choice<NearbyArea>> Areas { get; }

    public Choice<NearbyArea> Area
    {
        get => Areas.FirstOrDefault(choice => choice.Value == Saved.Nearby) ?? Areas[0];
        set
        {
            if (value is not null && value.Value != Saved.Nearby)
            {
                Save(Saved with { Nearby = value.Value });
                OnPropertyChanged();
                FilterNearby();
            }
        }
    }

    /// <summary>Those with the most influence first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<IncursionItem> Incursions { get; private set; } = [];

    [ObservableProperty]
    public partial string? NoIncursions { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<InsurgencyItem> Insurgencies { get; private set; } = [];

    [ObservableProperty]
    public partial string? NoInsurgencies { get; private set; }

    /// <summary>The storms that the filters let through, in the chosen order.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedStorm))]
    public partial IReadOnlyList<StormItem> Storms { get; private set; } = [];

    [ObservableProperty]
    public partial string? NoStorms { get; private set; }

    /// <summary>The first storm on show in the selected system. Null if there is none.</summary>
    public StormItem? SelectedStorm => Storms.FirstOrDefault(storm => storm.System == SelectedSystem);

    public IReadOnlyList<Choice<StormOrder>> StormOrders { get; }

    public Choice<StormOrder> StormsBy
    {
        get => StormOrders.FirstOrDefault(choice => choice.Value == Saved.Storms) ?? StormOrders[0];
        set
        {
            if (value is not null && value.Value != Saved.Storms)
            {
                Save(Saved with { Storms = value.Value });
                OnPropertyChanged();
                FilterStorms();
            }
        }
    }

    // A list says null for a moment when its choices change.
    [ObservableProperty]
    public partial IReadOnlyList<Choice<RegionId?>> StormRegions { get; private set; } = [];

    public Choice<RegionId?> StormRegion
    {
        get => StormRegions.FirstOrDefault(choice => choice.Value == _onlyRegion) ?? StormRegions[0];
        set
        {
            if (value is not null && value.Value != _onlyRegion)
            {
                _onlyRegion = value.Value;
                TellStormFilters();
            }
        }
    }

    public IReadOnlyList<Choice<StormKind?>> StormKinds { get; }

    public Choice<StormKind?> StormKind
    {
        get => StormKinds.FirstOrDefault(choice => choice.Value == _onlyKind) ?? StormKinds[0];
        set
        {
            if (value is not null && value.Value != _onlyKind)
            {
                _onlyKind = value.Value;
                TellStormFilters();
            }
        }
    }

    public bool HasStormFilters => _onlyRegion is not null || _onlyKind is not null;

    /// <summary>How the four militias stand, those with the most systems first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<MilitiaItem> Militias { get; private set; } = [];

    [ObservableProperty]
    public partial string? NoWar { get; private set; }

    /// <summary>The systems that somebody fights for, as far as the filter lets them through and in the chosen order.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ContestedItem> Contested { get; private set; } = [];

    /// <summary>Why no system is listed although there is a war. Null if some are.</summary>
    [ObservableProperty]
    public partial string? NoContested { get; private set; }

    public IReadOnlyList<Choice<ContestedOrder>> ContestedOrders { get; }

    public Choice<ContestedOrder> ContestedBy
    {
        get => ContestedOrders.FirstOrDefault(choice => choice.Value == Saved.Contested) ?? ContestedOrders[0];
        set
        {
            if (value is not null && value.Value != Saved.Contested)
            {
                Save(Saved with { Contested = value.Value });
                OnPropertyChanged();
                FilterContested();
            }
        }
    }

    [ObservableProperty]
    public partial IReadOnlyList<Choice<FactionId?>> Factions { get; private set; } = [];

    public Choice<FactionId?> Faction
    {
        get => Factions.FirstOrDefault(choice => choice.Value == _onlyFaction) ?? Factions[0];
        set
        {
            if (value is not null && value.Value != _onlyFaction)
            {
                _onlyFaction = value.Value;
                OnPropertyChanged();
                FilterContested();
            }
        }
    }

    /// <summary>The map in use shows what the tab is about. To turn it off brings back what the map showed before.</summary>
    public bool IsHighlighted
    {
        get => Highlight(Look) is { } wanted && wanted == Look;
        set
        {
            if (value == IsHighlighted || Highlight(Look) is not { } wanted)
            {
                return;
            }

            string map = _maps.Active;
            if (value)
            {
                _before = (map, Look);
                _maps.SetLooks(new Dictionary<string, MapLook> { [map] = wanted });
                return;
            }

            // Only what the tab changed. The player may have chosen something else for the rest, or highlighted another tab as well.
            var before = _before is { } known && known.Map == map && Highlight(known.Look) != known.Look ? known.Look : new MapLook();
            before = Tab is ConflictTab.Incursions or ConflictTab.Storms ? Look with { Ground = before.Ground } : Look with { Lens = before.Lens };
            _before = null;
            _maps.SetLooks(new Dictionary<string, MapLook> { [map] = before });
        }
    }

    private MapLook Look => _maps.LookOf(_maps.Active);

    private ConflictSettings Saved => _settings.Current.Conflicts ?? new();

    protected override void OnShown()
    {
        Refresh(Parts);
        OnPropertyChanged(nameof(IsHighlighted));
        OnPropertyChanged(nameof(SelectedSystem));
        OnPropertyChanged(nameof(SelectedStorm));
    }

    protected override IDisposable? Lease() => _world.Use(Parts);

    /// <summary>The map's own way to show what the tab is about. Null for the overview.</summary>
    private MapLook? Highlight(MapLook look) => Tab switch
    {
        ConflictTab.Incursions => look with { Ground = GroundKind.Incursions },
        ConflictTab.Insurgencies => look with { Lens = LensKind.Insurgency },
        ConflictTab.Storms => look with { Ground = GroundKind.Storms },
        ConflictTab.War => look with { Lens = LensKind.War },
        _ => null,
    };

    [RelayCommand]
    private void Open(ConflictTab tab) => Tab = tab;

    [RelayCommand]
    private void ClearStormFilters()
    {
        (_onlyRegion, _onlyKind) = (null, null);
        TellStormFilters();
    }

    private static int CompareText(string one, string other) => string.Compare(one, other, Strings.Culture, System.Globalization.CompareOptions.IgnoreCase);

    private static Comparer<string> ByText { get; } = Comparer<string>.Create(CompareText);

    /// <summary>The old list if it says the same, so that nobody draws it again.</summary>
    private static IReadOnlyList<T> Keep<T>(IReadOnlyList<T> before, IReadOnlyList<T> now) => before.SequenceEqual(now) ? before : now;

    /// <summary>The same, with the old items for those that say the same.</summary>
    private static IReadOnlyList<T> KeepItems<T>(IReadOnlyList<T> before, IEnumerable<T> now)
        where T : ConflictItem
    {
        var known = before.ToDictionary(item => item.Key);
        return Keep(before, [.. now.DistinctBy(item => item.Key).Select(item => known.GetValueOrDefault(item.Key) ?? item)]);
    }

    private void Save(ConflictSettings settings) => _settings.Change(s => s with { Conflicts = settings });

    /// <summary>Only what is new is made again.</summary>
    private void Refresh(WorldParts parts)
    {
        if (IsShown && parts.HasFlag(WorldParts.Names))
        {
            FindLogos();
        }

        if (!IsShown || (parts & Parts) == 0)
        {
            return;
        }

        if (parts.HasFlag(WorldParts.Incursions))
        {
            Incursions = KeepItems(Incursions, (_world.Incursions?.Incursions ?? []).OrderByDescending(incursion => incursion.Influence).Select(Make));
            NoIncursions = Incursions.Count > 0 ? null : Missing(_world.Incursions is null);
        }

        if (parts.HasFlag(WorldParts.Insurgencies))
        {
            Insurgencies = KeepItems(Insurgencies, (_world.Insurgencies?.Insurgencies ?? []).Select(Make));
            NoInsurgencies = Insurgencies.Count > 0 ? null : _world.IsWebPage ? Strings.InsurgenciesNotInBrowser : Missing(_world.Insurgencies is null);
        }

        if (parts.HasFlag(WorldParts.Storms))
        {
            _storms = KeepItems(_storms, (_world.Storms?.Storms ?? []).Select(Make));
            TellTime();
            MakeStormChoices();
            FilterStorms();
        }

        if (parts.HasFlag(WorldParts.War))
        {
            RefreshWar();
        }

        TellDistances();
        Summaries = Keep(Summaries, MakeSummaries());
        FilterNearby();
    }

    private void RefreshWar()
    {
        var war = _world.War?.Systems.Values ?? [];
        var facts = war.GroupBy(system => system.Occupier).OrderByDescending(side => side.Count()).ThenBy(side => side.Key.Value).Select(side => new MilitiaFacts(
            side.Key, _maps.Name(side.Key), side.Count(), side.Count(system => system.Position == WarPosition.Frontline), side.Count(system => system.Owner != system.Occupier),
            side.OrderByDescending(system => system.Progress).ThenBy(system => system.System.Value).First().System)).ToList();
        if (!facts.SequenceEqual(Militias.Select(militia => militia.Facts)))
        {
            Militias = [.. facts.Select(militia => new MilitiaItem(militia, new RelayCommand(() => _navigation.ShowSystem(militia.Hardest))))];
        }

        _contested = KeepItems(_contested, war.Where(system => system.Points > 0).OrderByDescending(system => system.Progress).ThenBy(system => system.System.Value).Select(Make));
        FindLogos();
        NoWar = Militias.Count > 0 ? null : Missing(_world.War is null);
        MakeFactionChoices();
        FilterContested();
    }

    /// <summary>They are asked for as soon as the factions are known, so that changing the tab asks for nothing.</summary>
    private void FindLogos()
    {
        foreach (var militia in Militias)
        {
            militia.Logo = _world.LogoOf(militia.Facts.Faction);
        }
    }

    private void TellTime()
    {
        var now = _world.Now;
        foreach (var storm in _storms)
        {
            storm.Update(now);
        }
    }

    private void TellDistances()
    {
        _place = _live.ActiveCharacter?.System;
        HasPlace = _place is not null;
        foreach (var item in All())
        {
            item.Update(system => _live.JumpsBetween(_place, system));
        }
    }

    private IEnumerable<ConflictItem> All() => Incursions.Concat<ConflictItem>(Insurgencies).Concat(_storms).Concat(_contested);

    private void FilterNearby()
    {
        var region = _place is { } place ? _maps.Data.Find(place)?.Region : null;
        var all = All().ToList();
        var near = !HasPlace ? all : all.Where(item => Area.Value switch
        {
            NearbyArea.Region => region is not null && item.Systems.Any(system => _maps.Data.Find(system)?.Region == region),
            NearbyArea.FiveJumps => item.Jumps <= 5,
            NearbyArea.TenJumps => item.Jumps <= 10,
            _ => true,
        });

        // Sorting keeps the order of those that are equally far.
        Nearby = Keep(Nearby, [.. near.OrderBy(item => item.Jumps ?? int.MaxValue)]);
        bool isWaiting = _world is { Incursions: null, Insurgencies: null, Storms: null, War: null };
        NoNearby = Nearby.Count > 0 ? null : all.Count > 0 ? Strings.NearbyNone : Missing(isWaiting);
    }

    private void TellStormFilters()
    {
        OnPropertyChanged(nameof(StormRegion));
        OnPropertyChanged(nameof(StormKind));
        OnPropertyChanged(nameof(HasStormFilters));
        FilterStorms();
    }

    /// <summary>What the filter offers: where there are storms, and what is chosen.</summary>
    private void MakeStormChoices()
    {
        var regions = Keep(StormRegions,
        [
            new(null, Strings.AnyRegion),
            .. _storms.Select(storm => _maps.Data.Find(storm.System)?.Region).Append(_onlyRegion).OfType<RegionId>().Distinct()
                .Select(region => new Choice<RegionId?>(region, _maps.Data[region].Name.In(_maps.Language))).OrderBy(choice => choice.Name, ByText),
        ]);
        if (regions != StormRegions)
        {
            StormRegions = regions;
            OnPropertyChanged(nameof(StormRegion));
        }
    }

    private void FilterStorms()
    {
        var shown = _storms.Where(storm => (_onlyKind is null || storm.Storm.Kind == _onlyKind) && (_onlyRegion is null || _maps.Data.Find(storm.System)?.Region == _onlyRegion))
            .OrderBy(storm => storm.Storm.Since);
        Storms = Keep(Storms, [.. StormsBy.Value switch
        {
            StormOrder.Newest => shown.OrderByDescending(storm => storm.Storm.Since),
            StormOrder.System => shown.OrderBy(storm => storm.Name, ByText),
            StormOrder.Region => shown.OrderBy(storm => storm.Region, ByText),
            StormOrder.Kind => shown.OrderBy(storm => storm.Kind, ByText),
            _ => shown,
        }]);
        NoStorms = Storms.Count > 0 ? null : _storms.Count > 0 ? Strings.ConflictsAllHidden : Missing(_world.Storms is null);
    }

    private void MakeFactionChoices()
    {
        var factions = Keep(Factions,
        [
            new(null, Strings.AnyFaction),
            .. Militias.Select(militia => (FactionId?)militia.Facts.Faction).Append(_onlyFaction).OfType<FactionId>().Distinct()
                .Select(faction => new Choice<FactionId?>(faction, _maps.Name(faction))).OrderBy(choice => choice.Name, ByText),
        ]);
        if (factions != Factions)
        {
            Factions = factions;
            OnPropertyChanged(nameof(Faction));
        }
    }

    private void FilterContested()
    {
        // They come with the most contested first, and sorting keeps the order of those that are equal.
        var shown = _contested.Where(system => _onlyFaction is null || system.War.Occupier == _onlyFaction);
        Contested = Keep(Contested, [.. ContestedBy.Value switch
        {
            ContestedOrder.LeastContested => shown.OrderBy(system => system.Progress),
            ContestedOrder.System => shown.OrderBy(system => system.Name, ByText),
            ContestedOrder.Faction => shown.OrderBy(system => system.Faction, ByText),
            _ => shown,
        }]);
        NoContested = Contested.Count > 0 || NoWar is not null ? null : _contested.Count > 0 ? Strings.ConflictsAllHidden : Strings.NothingContested;
    }

    private IReadOnlyList<ConflictSummary> MakeSummaries()
    {
        var war = _world.War?.Systems.Values ?? [];
        return
        [
            Of(ConflictTab.Incursions, Strings.TabIncursions, Icons.Incursion, "conflict-incursion", Incursions.Count, NoIncursions, _world.Incursions is null,
                Counts((_world.Incursions?.Incursions ?? []).CountBy(incursion => incursion.State).OrderBy(state => state.Key).Select(state => (WorldText.Of(state.Key), state.Value)))),
            Of(ConflictTab.Insurgencies, Strings.TabInsurgencies, Icons.Insurgency, "conflict-insurgency", Insurgencies.Count, NoInsurgencies, _world.Insurgencies is null,
                string.Join(" · ", Insurgencies.Select(insurgency => insurgency.Name).Distinct())),
            Of(ConflictTab.Storms, Strings.Storms, Icons.Storm, "conflict-storm", _storms.Count, _storms.Count > 0 ? null : Missing(_world.Storms is null), _world.Storms is null,
                Counts(_storms.CountBy(storm => storm.Storm.Kind).OrderBy(kind => kind.Key).Select(kind => (WorldText.NameOf(kind.Key), kind.Value)))),
            Of(ConflictTab.War, Strings.LensWar, Icons.Conflicts, "conflict-war", Militias.Count, NoWar, _world.War is null,
                Counts([(Strings.WarFrontline, war.Count(system => system.Position == WarPosition.Frontline)), (Strings.ColumnContested, _contested.Count)])),
        ];

        static ConflictSummary Of(ConflictTab tab, string name, string icon, string look, int count, string? missing, bool isUnknown, string text) =>
            new(tab, name, icon, look, isUnknown ? Unknown : count.ToString(Strings.Culture), missing ?? text);

        static string Counts(IEnumerable<(string Name, int Count)> counts) => string.Join(" · ", counts.Select(count => $"{count.Name}: {count.Count}"));
    }

    private string Missing(bool isUnknown) => !_world.HasInternet ? Strings.LensNoInternet : isUnknown ? Strings.LensWaiting : Strings.NothingNow;

    private string RegionOf(SystemId system) => _maps.Data.Find(system) is { } known ? _maps.Data[known.Region].Name.In(_maps.Language) : "";

    private RelayCommand ShowRegionOf(SystemId system)
    {
        var region = _maps.Data.Find(system)?.Region;
        return new(() => _navigation.ShowRegion(region!.Value), () => region is not null);
    }

    private IncursionItem Make(Incursion incursion)
    {
        var constellation = _maps.Data.Find(incursion.Constellation);
        string staging = _maps.Name(incursion.Staging);
        return new(incursion, staging)
        {
            Name = constellation?.Name.In(_maps.Language) ?? staging,
            Region = constellation is null ? RegionOf(incursion.Staging) : _maps.Data[constellation.Region].Name.In(_maps.Language),
            Show = new RelayCommand(() => _navigation.ShowConstellation(incursion.Constellation)),
            ShowStaging = new RelayCommand(() => _navigation.ShowSystem(incursion.Staging)),
            ShowRegion = ShowRegionOf(incursion.Staging),
        };
    }

    private InsurgencyItem Make(Insurgency insurgency) => new(
        insurgency, _maps.Name(insurgency.Origin), new(insurgency.Systems.Count(system => system.CorruptionStage >= LastStage), insurgency.CorruptionGoal),
        new(insurgency.Systems.Count(system => system.SuppressionStage >= LastStage), insurgency.SuppressionGoal))
    {
        Name = _maps.Name(insurgency.Pirates),
        Region = RegionOf(insurgency.Origin),
        Show = new RelayCommand(() => _navigation.ShowSystem(insurgency.Origin)),
        ShowRegion = ShowRegionOf(insurgency.Origin),
    };

    private StormItem Make(Storm storm) => new(storm, _world.Now)
    {
        Name = _maps.Name(storm.Center),
        Region = RegionOf(storm.Center),
        Show = new RelayCommand(() => _navigation.ShowSystem(storm.Center)),
        ShowRegion = ShowRegionOf(storm.Center),
    };

    private ContestedItem Make(WarSystem system) => new(system, _maps.Name(system.Occupier))
    {
        Name = _maps.Name(system.System),
        Region = RegionOf(system.System),
        Show = new RelayCommand(() => _navigation.ShowSystem(system.System)),
        ShowRegion = ShowRegionOf(system.System),
    };
}

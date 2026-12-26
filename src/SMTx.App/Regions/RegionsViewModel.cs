using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Alerts;
using SMTx.App.Characters;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Travel;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Core.Routes;

namespace SMTx.App.Regions;

/// <summary>All regions as boxes with lines between those that a gate joins. Says one thing about each, and leads to the map.</summary>
public sealed partial class RegionsViewModel : PanelViewModel
{
    private const int MostFound = 8;

    private readonly MapWorkspace _maps;
    private readonly WorldData _world;
    private readonly Situation _situation;
    private readonly RouteService _routes;
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;
    private readonly RegionGraph _graph;
    private readonly RegionFacts _facts;
    private readonly Dictionary<RegionId, RegionItem> _byId;
    private RegionItem? _pointed;

    public RegionsViewModel(string id, MapWorkspace maps, LiveData live, WorldData world, Situation situation, TravelService travel, Navigation navigation, SettingsService settings, ISystemServices services, CharacterSwitchViewModel characters)
        : base(id)
    {
        (_maps, _world, _situation, _routes, _navigation, _settings, Characters) = (maps, world, situation, travel.Routes, navigation, settings, characters);
        var owners = new RegionOwners(world, maps, situation, navigation, services);
        _graph = new RegionGraph(maps.Data);
        _facts = new RegionFacts(maps, live, world, situation, owners);
        Items =
        [
            .. RegionsLayout.Place(maps.Data).Select(box =>
            {
                var region = maps.Data[box.Region];
                return new RegionItem(box, region.Name.In(maps.Language), region.Faction?.In(maps.Language), EmpireColour(region.Faction?.English));
            }),
        ];
        _byId = Items.ToDictionary(item => item.Id);
        Links = [.. _graph.Links.Select(link => new RegionLink(_byId[link.A], _byId[link.B]))];
        Inspector = new RegionInspectorViewModel(this, _graph, _facts, owners, maps, live, world, situation, travel.Routes, navigation, settings);
        Overlays =
        [
            new(RegionOverlay.Standings, Strings.GroundStandings), new(RegionOverlay.Sovereignty, Strings.PanelSovereignty), new(RegionOverlay.NpcKills, Strings.LensRatting),
            new(RegionOverlay.PlayerKills, Strings.PlayerKills), new(RegionOverlay.Jumps, Strings.LensTravel), new(RegionOverlay.Intel, Strings.PanelIntel),
            new(RegionOverlay.Incursions, Strings.TabIncursions), new(RegionOverlay.Insurgencies, Strings.TabInsurgencies), new(RegionOverlay.Storms, Strings.Storms),
        ];
        Reaches = [.. Enumerable.Range(1, RegionsSettings.FarthestReach).Select(reach => new Choice<int>(reach, Strings.Format(Strings.ConnectionCount, reach)))];
        navigation.SelectionChanged += MarkCurrent;
        situation.StandingsChanged += Refresh;
        situation.KillsChanged += RefreshInspector;
        situation.RewindChanged += Refresh;
        live.IntelChanged += OnIntelChanged;
        live.StatusChanged += OnIntelChanged;
        live.CharactersChanged += RefreshInspector;
        world.Changed += OnWorldChanged;
        travel.Routes.Changed += OnRouteChanged;
        maps.ThemeChanged += OnThemeChanged;
        OnDispose(() =>
        {
            navigation.SelectionChanged -= MarkCurrent;
            situation.StandingsChanged -= Refresh;
            situation.KillsChanged -= RefreshInspector;
            situation.RewindChanged -= Refresh;
            live.IntelChanged -= OnIntelChanged;
            live.StatusChanged -= OnIntelChanged;
            live.CharactersChanged -= RefreshInspector;
            world.Changed -= OnWorldChanged;
            travel.Routes.Changed -= OnRouteChanged;
            maps.ThemeChanged -= OnThemeChanged;
            Inspector.Dispose();
        });
        MarkCurrent();

        void OnWorldChanged(WorldParts parts)
        {
            if ((parts & (WorldParts.Sovereignty | WorldParts.Names | WorldParts.Activity | _facts.Needs(Overlay.Value))) != 0)
            {
                Refresh();
            }
            else if ((parts & RegionInspectorViewModel.Parts) != 0)
            {
                RefreshInspector();
            }
        }

        void OnIntelChanged()
        {
            if (Overlay.Value == RegionOverlay.Intel)
            {
                Refresh();
            }
            else
            {
                RefreshInspector();
            }
        }

        void OnRouteChanged()
        {
            if (IsShown)
            {
                MarkRoute();
                TellAvoided();
                RefreshInspector();
            }
        }

        void OnThemeChanged() => OnPropertyChanged(nameof(RouteColour));

        void MarkCurrent()
        {
            var current = navigation.Selected is { } system ? maps.Data[system].Region : default;
            foreach (var item in Items)
            {
                item.IsCurrent = item.Id == current;
            }
        }
    }

    /// <summary>The player asked for a region by name, so it has to be in view.</summary>
    public event Action<RegionItem>? Found;

    public static PanelInfo Info(MapWorkspace maps, LiveData live, WorldData world, Situation situation, TravelService travel, Navigation navigation, SettingsService settings, ISystemServices services, CharacterSwitchViewModel characters) => new(
        "regions", () => Strings.PanelRegions, Icons.Regions, id => new RegionsViewModel(id, maps, live, world, situation, travel, navigation, settings, services, characters), SuitsSmallScreen: false, IsMain: true);

    public IReadOnlyList<RegionItem> Items { get; }

    public IReadOnlyList<RegionLink> Links { get; }

    /// <summary>Everything about the selected region, if the player wants it beside the map.</summary>
    public RegionInspectorViewModel Inspector { get; }

    /// <summary>Whose standings count: the active character of the whole app.</summary>
    public CharacterSwitchViewModel Characters { get; }

    /// <summary>Whose standings these are. Null if there is only one character.</summary>
    [ObservableProperty]
    public partial string? Whose { get; private set; }

    /// <summary>Why the boxes do not say what they should. Null if they do.</summary>
    [ObservableProperty]
    public partial string? Problem { get; private set; }

    /// <summary>Which hour the numbers in the boxes are about. Null if they are about now.</summary>
    [ObservableProperty]
    public partial string? Time { get; private set; }

    public IReadOnlyList<Choice<RegionOverlay>> Overlays { get; }

    /// <summary>What the boxes say. One thing at a time.</summary>
    public Choice<RegionOverlay> Overlay
    {
        get => Overlays.FirstOrDefault(choice => choice.Value == Saved.Overlay) ?? Overlays[0];
        set
        {
            if (value is not null && value.Value != Saved.Overlay)
            {
                Save(saved => saved with { Overlay = value.Value });
                OnPropertyChanged();
                RenewLease();
                Refresh();
            }
        }
    }

    public bool HighlightsLinks
    {
        get => Saved.HighlightsLinks;
        set
        {
            if (value != HighlightsLinks)
            {
                Save(saved => saved with { HighlightsLinks = value });
                OnPropertyChanged();
                Mark();
            }
        }
    }

    /// <summary>Everything that is not around the selected region steps back.</summary>
    public bool IsFocused
    {
        get => Saved.IsFocused;
        set
        {
            if (value != IsFocused)
            {
                Save(saved => saved with { IsFocused = value });
                OnPropertyChanged();
                Mark();
            }
        }
    }

    public IReadOnlyList<Choice<int>> Reaches { get; }

    public Choice<int> Reach
    {
        get => Reaches.FirstOrDefault(choice => choice.Value == Saved.FocusReach) ?? Reaches[0];
        set
        {
            if (value is not null && value.Value != Saved.FocusReach)
            {
                Save(saved => saved with { FocusReach = value.Value });
                OnPropertyChanged();
                Mark();
            }
        }
    }

    /// <summary>One click opens a map, as it did before regions could be selected.</summary>
    public bool ClickOpens
    {
        get => Saved.ClickOpens;
        set
        {
            if (value != ClickOpens)
            {
                Save(saved => saved with { ClickOpens = value });
                OnPropertyChanged();
                OnPropertyChanged(nameof(Hint));
            }
        }
    }

    public bool ShowsInspector
    {
        get => Saved.ShowsInspector;
        set
        {
            if (value != ShowsInspector)
            {
                Save(saved => saved with { ShowsInspector = value });
                OnPropertyChanged();
                RenewLease();
                RefreshInspector();
                RefreshCards();
            }
        }
    }

    /// <summary>For text of the usual size.</summary>
    public double InspectorWidth
    {
        get => Math.Max(Saved.InspectorWidth, RegionsSettings.LeastWidth);
        set => Save(saved => saved with { InspectorWidth = Math.Round(value) });
    }

    /// <summary>What a click does.</summary>
    public string Hint => ClickOpens ? Strings.RegionsHint : Strings.RegionsHintSelect;

    /// <summary>The region that the inspector and the menu are about. Null for none.</summary>
    public RegionItem? Selected
    {
        get;
        set
        {
            if (value != field)
            {
                field = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasSelection));
                TellAvoided();
                Mark();
                RefreshInspector();
                RefreshCards();
            }
        }
    }

    public bool HasSelection => Selected is not null;

    /// <summary>The region under the pointer at a glance. Null for none, and for the selected one, which has a card or the inspector.</summary>
    [ObservableProperty]
    public partial RegionCard? Preview { get; private set; }

    /// <summary>The selected region at a glance. Null for none, and while the inspector says more.</summary>
    [ObservableProperty]
    public partial RegionCard? Card { get; private set; }

    /// <summary>What <see cref="AvoidCommand"/> would do.</summary>
    public string AvoidText => Strings.Format(Avoids ? Strings.AvoidNoLonger : Strings.AvoidNamed, Selected?.Name);

    public bool Avoids => Selected is { } region && _routes.IsAvoided(region.Id.Value);

    /// <summary>The colour that the maps have for a route.</summary>
    public SKColor RouteColour => _maps.Theme.Route;

    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FoundNothing))]
    public partial IReadOnlyList<RegionItem> Results { get; private set; } = [];

    public bool FoundNothing => Results.Count == 0 && SearchText.Trim().Length > 0;

    private RegionsSettings Saved => _settings.Current.Regions ?? new();

    public RegionItem? Find(RegionId region) => _byId.GetValueOrDefault(region);

    /// <summary>What a click or tap does: it selects a region, or opens its map if the player prefers that.</summary>
    public void Activate(RegionItem region)
    {
        if (ClickOpens)
        {
            Open(region);
        }
        else
        {
            Selected = region;
        }
    }

    /// <summary>Goes to a region on the map in use.</summary>
    public void Open(RegionItem region) => _navigation.ShowRegion(region.Id);

    /// <summary>Picks out a region's neighbours, or nothing.</summary>
    public void PointTo(RegionItem? region)
    {
        if (region != _pointed)
        {
            _pointed = region;
            Mark();
            RefreshPreview();
        }
    }

    protected override IDisposable? Lease() =>
        _world.Use(WorldParts.Sovereignty | WorldParts.Standings | _facts.Needs(Overlay.Value) | (ShowsInspector ? RegionInspectorViewModel.Parts : WorldParts.None));

    protected override void OnShown()
    {
        MarkRoute();
        TellAvoided();
        Refresh();
    }

    protected override void OnHidden() => PointTo(null);

    private static SKColor? EmpireColour(string? faction) => faction switch
    {
        "Amarr Empire" => new SKColor(0xFFD0A94A),
        "Caldari State" => new SKColor(0xFF5A93C8),
        "Gallente Federation" => new SKColor(0xFF4FA88C),
        "Minmatar Republic" => new SKColor(0xFFBF5B4B),
        _ => null,
    };

    [RelayCommand]
    private void ClearSelection() => Selected = null;

    [RelayCommand]
    private void ShowInspector() => ShowsInspector = true;

    [RelayCommand]
    private void CloseInspector() => ShowsInspector = false;

    [RelayCommand]
    private void OpenSelected()
    {
        if (Selected is { } region)
        {
            Open(region);
        }
    }

    /// <summary>Leaves only this region on the map in use, with the systems beyond its gates.</summary>
    [RelayCommand]
    private void ShowOnly()
    {
        if (Selected is { } region)
        {
            _maps.ShowOnly(_maps.Active, region.Id);
            _navigation.ShowPanel(_maps.Active);
        }
    }

    [RelayCommand]
    private void Avoid()
    {
        if (Selected is { } region)
        {
            _routes.Avoid(region.Id.Value, !Avoids);
            TellAvoided();
        }
    }

    /// <summary>Selects a region that was found by name.</summary>
    [RelayCommand]
    private void Pick(RegionItem? region)
    {
        if ((region ?? Results.FirstOrDefault()) is { } found)
        {
            Selected = found;
            SearchText = "";
            Found?.Invoke(found);
        }
    }

    partial void OnSearchTextChanged(string value) => Results =
    [
        .. _maps.Search.Find(value, int.MaxValue).Where(place => place.Kind == PlaceKind.Region).Select(place => Find(new RegionId(place.Id))).OfType<RegionItem>().Take(MostFound),
    ];

    private void Save(Func<RegionsSettings, RegionsSettings> change) => _settings.Change(s => s with { Regions = change(s.Regions ?? new()) });

    private void TellAvoided()
    {
        OnPropertyChanged(nameof(AvoidText));
        OnPropertyChanged(nameof(Avoids));
    }

    private void Refresh()
    {
        if (!IsShown)
        {
            return;
        }

        var overlay = Overlay.Value;
        Whose = WorldText.Whose(_situation);
        (Problem, Time) = (_facts.Problem(overlay), _facts.TimeOf(overlay));
        var standings = _facts.Standings();
        var readings = _facts.Read(overlay, standings);
        foreach (var item in Items)
        {
            item.Standing = standings.TryGetValue(item.Id, out double standing) ? standing : null;
            item.NamesFaction = overlay == RegionOverlay.Standings;
            item.Reading = readings.TryGetValue(item.Id, out var reading) ? reading : null;
        }

        RefreshInspector();
        RefreshCards();
    }

    private void RefreshInspector()
    {
        if (IsShown && ShowsInspector)
        {
            Inspector.Refresh(Selected);
        }
    }

    private void RefreshCards()
    {
        Card = Selected is { } selected && !ShowsInspector ? Keep(Card, MakeCard(selected)) : null;
        RefreshPreview();
    }

    private void RefreshPreview() => Preview = _pointed is { } pointed && pointed != Selected ? Keep(Preview, MakeCard(pointed)) : null;

    private RegionCard MakeCard(RegionItem region) => new(region, [.. _facts.Glance(region.Id, region.Standing)], _facts.ActivityTime);

    private static RegionCard Keep(RegionCard? before, RegionCard now) => before is not null && before.Region == now.Region && before.Time == now.Time && before.Facts.SequenceEqual(now.Facts) ? before : now;

    /// <summary>Says for every box and line how it stands to the region under the pointer and to the selected one. Nothing is laid out or read for it.</summary>
    private void Mark()
    {
        var pointed = HighlightsLinks ? _pointed : null;
        var around = Selected is { } start && (HighlightsLinks || IsFocused) ? _graph.Within(start.Id, IsFocused ? Reach.Value : 1) : null;
        var linked = pointed is null ? [] : _graph.NeighboursOf(pointed.Id);
        foreach (var item in Items)
        {
            item.IsSelected = item == Selected;
            item.IsLinked = linked.Contains(item.Id);
            item.IsNear = !item.IsSelected && around?.ContainsKey(item.Id) == true;
            item.IsDim = around is not null && !item.IsSelected && !item.IsNear && !item.IsLinked && item != pointed;
        }

        foreach (var link in Links)
        {
            link.IsLinked = pointed is not null && (link.A == pointed || link.B == pointed);
            link.IsSelected = around is not null && (link.A == Selected || link.B == Selected);

            // Lines between two that are equally far lead nowhere from the selected one.
            link.IsNear = !link.IsSelected && around is not null && around.TryGetValue(link.A.Id, out int one) && around.TryGetValue(link.B.Id, out int other) && one != other;
            link.IsDim = (pointed is not null || around is not null) && !link.IsLinked && !link.IsSelected && !link.IsNear;
        }
    }

    /// <summary>The route is the one that the app has already. A border that it crosses without a stargate has no line.</summary>
    private void MarkRoute()
    {
        var crossed = _routes.Route.Steps.Where(step => step.By is { Kind: LinkKind.Stargate }).Select(step => (From: _maps.Data.Find(step.By!.Value.From)?.Region, To: _maps.Data.Find(step.System)?.Region))
            .Where(step => step.From != step.To).ToHashSet();
        foreach (var link in Links)
        {
            link.IsRoute = crossed.Contains((link.A.Id, link.B.Id)) || crossed.Contains((link.B.Id, link.A.Id));
        }
    }
}

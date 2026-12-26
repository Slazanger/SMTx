using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Map;

namespace SMTx.App.Regions;

/// <summary>A region in the overview.</summary>
public sealed partial class RegionItem(RegionBox box, string name, string? faction, SKColor? empire, IRelayCommand show) : ObservableObject
{
    public RegionId Id => box.Region;

    public double X => box.X;

    public double Y => box.Y;

    public string Name => name;

    public string? Faction => faction;

    /// <summary>What the active character thinks of those who hold it, on average. Null if they are strangers, or nobody is signed in.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Detail), nameof(Edge))]
    public partial double? Standing { get; set; }

    /// <summary>The line under the name.</summary>
    public string? Detail => Standing is { } standing ? $"{WorldText.Of(Standings.LevelOf(standing))} ({standing.ToString("+0.#;−0.#", Strings.Culture)})" : faction;

    /// <summary>The colour of the standing or of an empire. The line under the name says the same.</summary>
    public SKColor? Edge => Standing is { } standing ? LensColours.OfStanding(Standings.LevelOf(standing) - StandingLevel.Neutral) : empire;

    public IRelayCommand Show => show;

    /// <summary>A gate joins it to the region under the pointer.</summary>
    [ObservableProperty]
    public partial bool IsLinked { get; set; }

    /// <summary>The selected system is in it.</summary>
    [ObservableProperty]
    public partial bool IsCurrent { get; set; }
}

public sealed partial class RegionLink(RegionItem a, RegionItem b) : ObservableObject
{
    public RegionItem A => a;

    public RegionItem B => b;

    [ObservableProperty]
    public partial bool IsLinked { get; set; }
}

/// <summary>All regions as boxes with lines between those that a gate joins. Leads to the map.</summary>
public sealed partial class RegionsViewModel : PanelViewModel
{
    /// <summary>Less than this is not worth a colour.</summary>
    private const double Least = 0.55;

    private readonly MapWorkspace _maps;
    private readonly WorldData _world;
    private readonly Situation _situation;
    private readonly Dictionary<RegionId, int> _systems;

    public RegionsViewModel(string id, MapWorkspace maps, WorldData world, Situation situation, Navigation navigation)
        : base(id)
    {
        (_maps, _world, _situation) = (maps, world, situation);
        _systems = maps.Data.Systems.GroupBy(system => system.Region).ToDictionary(region => region.Key, region => region.Count());
        Items =
        [
            .. RegionsLayout.Place(maps.Data).Select(box =>
            {
                var region = maps.Data[box.Region];
                return new RegionItem(box, region.Name.In(maps.Language), region.Faction?.In(maps.Language), EmpireColour(region.Faction?.English), new RelayCommand(() => navigation.ShowRegion(box.Region)));
            }),
        ];
        var byId = Items.ToDictionary(item => item.Id);
        Links = [.. RegionsLayout.Links(maps.Data).Select(link => new RegionLink(byId[link.A], byId[link.B]))];
        navigation.SelectionChanged += MarkCurrent;
        situation.StandingsChanged += Refresh;
        world.Changed += OnWorldChanged;
        OnDispose(() =>
        {
            navigation.SelectionChanged -= MarkCurrent;
            situation.StandingsChanged -= Refresh;
            world.Changed -= OnWorldChanged;
        });
        MarkCurrent();

        void OnWorldChanged(WorldParts parts)
        {
            if (parts.HasFlag(WorldParts.Sovereignty))
            {
                Refresh();
            }
        }

        void MarkCurrent()
        {
            var current = navigation.Selected is { } system ? maps.Data[system].Region : default;
            foreach (var item in Items)
            {
                item.IsCurrent = item.Id == current;
            }
        }
    }

    private static SKColor? EmpireColour(string? faction) => faction switch
    {
        "Amarr Empire" => new SKColor(0xFFD0A94A),
        "Caldari State" => new SKColor(0xFF5A93C8),
        "Gallente Federation" => new SKColor(0xFF4FA88C),
        "Minmatar Republic" => new SKColor(0xFFBF5B4B),
        _ => null,
    };

    /// <summary>Whose standings these are. Null if there is only one character.</summary>
    [ObservableProperty]
    public partial string? Whose { get; private set; }

    public IReadOnlyList<RegionItem> Items { get; }

    public IReadOnlyList<RegionLink> Links { get; }

    public static PanelInfo Info(MapWorkspace maps, WorldData world, Situation situation, Navigation navigation) => new(
        "regions", () => Strings.PanelRegions, Icons.Regions, id => new RegionsViewModel(id, maps, world, situation, navigation), SuitsSmallScreen: false, IsMain: true);

    protected override IDisposable? Lease() => _world.Use(WorldParts.Sovereignty | WorldParts.Standings);

    protected override void OnShown() => Refresh();

    private void Refresh()
    {
        if (!IsShown)
        {
            return;
        }

        Whose = WorldText.Whose(_situation);
        var sums = new Dictionary<RegionId, double>();
        if (_situation.Standings is { } standings)
        {
            foreach (var claim in _world.Sovereignty?.Claims.Values ?? [])
            {
                if (standings.Of(claim.Alliance, claim.Corporation) is { } standing && _maps.Data.Find(claim.System) is { } system)
                {
                    sums[system.Region] = sums.GetValueOrDefault(system.Region) + standing;
                }
            }
        }

        foreach (var item in Items)
        {
            // Systems of strangers count as neutral.
            double average = sums.GetValueOrDefault(item.Id) / _systems[item.Id];
            item.Standing = Math.Abs(average) > Least ? average : null;
        }
    }

    /// <summary>Picks out a region's neighbours, or nothing.</summary>
    public void PointTo(RegionItem? region)
    {
        var linked = Links.Where(link => region is not null && (link.A == region || link.B == region)).ToHashSet();
        foreach (var link in Links)
        {
            link.IsLinked = linked.Contains(link);
        }

        foreach (var item in Items)
        {
            item.IsLinked = item != region && linked.Any(link => link.A == item || link.B == item);
        }
    }
}

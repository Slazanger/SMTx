using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.Core.Maps;

namespace SMTx.App.Regions;

/// <summary>A region in the overview.</summary>
public sealed partial class RegionItem(RegionBox box, string name, string? faction, SKColor? empire, IRelayCommand show) : ObservableObject
{
    public RegionId Id => box.Region;

    public double X => box.X;

    public double Y => box.Y;

    public string Name => name;

    public string? Faction => faction;

    /// <summary>The colour of one of the four empires. The faction's name says the same.</summary>
    public SKColor? Empire => empire;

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
public sealed class RegionsViewModel : PanelViewModel
{
    public RegionsViewModel(string id, MapWorkspace maps, Navigation navigation)
        : base(id)
    {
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
        OnDispose(() => navigation.SelectionChanged -= MarkCurrent);
        MarkCurrent();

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

    public IReadOnlyList<RegionItem> Items { get; }

    public IReadOnlyList<RegionLink> Links { get; }

    public static PanelInfo Info(MapWorkspace maps, Navigation navigation) => new(
        "regions", () => Strings.PanelRegions, Icons.Regions, id => new RegionsViewModel(id, maps, navigation), SuitsSmallScreen: false, IsMain: true);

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

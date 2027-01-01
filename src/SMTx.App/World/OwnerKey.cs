using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>One owner in a map's legend. The item is kept while the map moves, so that its row is not recreated.</summary>
public sealed partial class OwnerKeyItem(long id, IRelayCommand highlight) : ObservableObject
{
    /// <summary>Highlights the owner on the map, or turns the highlight off.</summary>
    public IRelayCommand Highlight { get; } = highlight;

    /// <summary>The ID of the alliance or faction.</summary>
    public long Id { get; } = id;

    [ObservableProperty]
    public partial SKColor Colour { get; set; }

    /// <summary>An image file. Null while there is none.</summary>
    [ObservableProperty]
    public partial byte[]? Logo { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial string Name { get; set; } = "";

    /// <summary>Null without a standing.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial NameMark? Mark { get; set; }

    /// <summary>The number of their systems in view.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial int Count { get; set; }

    /// <summary>The owner is highlighted on the map.</summary>
    [ObservableProperty]
    public partial bool IsHighlighted { get; set; }

    public string Summary => $"{Name}\n{Strings.Format(Strings.SystemCount, Count)}{(Mark is { } mark ? $"\n{mark.Text}" : "")}";
}

/// <summary>
/// The legend for the owner colours on a map: everybody who holds a system in view, most systems first. A highlighted owner always stays listed,
/// so that the highlight can be turned off.
/// </summary>
public sealed partial class OwnerKey(MapNavigator navigator, ValueCalculator calculator, MapWorkspace maps, WorldData world, LiveSituation situation) : ObservableObject
{
    private readonly Dictionary<long, OwnerKeyItem> _made = [];
    private (MapCamera Camera, SKSize View, MapGeometry Geometry, ImmutableArray<BackgroundMark> Background, ImmutableArray<SystemValue> Values)? _seen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasItems))]
    public partial IReadOnlyList<OwnerKeyItem> Items { get; private set; } = [];

    public bool HasItems => Items.Count > 0;

    /// <summary>The number of owners with a system in view.</summary>
    [ObservableProperty]
    public partial int InView { get; private set; }

    /// <summary>Call this when the map may have moved. Costs next to nothing if it has not.</summary>
    public void Follow()
    {
        // Not during an animated move, which is only passing through.
        if (!navigator.Moving && _seen is { } seen && seen != Now)
        {
            Refresh();
        }
    }

    /// <summary>Call this when the owners, their names or their logos may have changed.</summary>
    public void Refresh()
    {
        _seen = Now;
        var items = new List<OwnerKeyItem>();
        foreach (var here in calculator.Owned().GroupBy(claim => claim.Owner!.Value))
        {
            int count = here.Count(claim => navigator.Shows(claim.System));
            bool isHighlighted = here.Key == maps.HighlightedOwner;
            if (count == 0 && !isHighlighted)
            {
                continue;
            }

            var claim = here.First();
            if (!_made.TryGetValue(here.Key, out var item))
            {
                _made.Add(here.Key, item = new OwnerKeyItem(here.Key, new RelayCommand(() => maps.HighlightOwner(here.Key == maps.HighlightedOwner ? null : here.Key))));
            }

            item.Colour = world.ColourOf(claim);
            item.Logo = claim.Alliance is { } alliance ? world.LogoOf(alliance) : world.LogoOf(claim.Faction!.Value);
            item.Name = WorldText.Owner(claim, maps, world) ?? Strings.UnknownName;
            item.Mark = NameMark.Of(situation, claim.Alliance, item.Name);
            item.Count = count;
            item.IsHighlighted = isHighlighted;
            items.Add(item);
        }

        InView = items.Count(item => item.Count > 0);
        List<OwnerKeyItem> sorted = [.. items.OrderByDescending(item => item.Count).ThenBy(item => item.Name, StringComparer.Create(Strings.Culture, ignoreCase: true)).ThenBy(item => item.Id)];
        if (!sorted.SequenceEqual(Items))
        {
            Items = sorted;
        }
    }

    /// <summary>Call this when the map does not show owners, or is not visible.</summary>
    public void Clear() => (_seen, Items, InView) = (null, [], 0);

    private (MapCamera, SKSize, MapGeometry, ImmutableArray<BackgroundMark>, ImmutableArray<SystemValue>) Now => (navigator.Camera, navigator.View, navigator.Geometry, navigator.MapValues.Background, navigator.MapValues.Values);
}

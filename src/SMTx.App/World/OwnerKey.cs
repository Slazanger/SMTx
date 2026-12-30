using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>One owner in the key of a map. It stays the same while the map moves, so that its row is not made again.</summary>
public sealed partial class OwnerKeyItem(long id, IRelayCommand highlight) : ObservableObject
{
    /// <summary>Lets them stand out on the map, or ends that.</summary>
    public IRelayCommand Highlight { get; } = highlight;

    /// <summary>The alliance or faction.</summary>
    public long Id { get; } = id;

    [ObservableProperty]
    public partial SKColor Colour { get; set; }

    /// <summary>An image file, or null while there is none.</summary>
    [ObservableProperty]
    public partial byte[]? Logo { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial string Name { get; set; } = "";

    /// <summary>Null without a standing.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial NameMark? Mark { get; set; }

    /// <summary>How many of their systems are in view.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial int Count { get; set; }

    /// <summary>They stand out on the map.</summary>
    [ObservableProperty]
    public partial bool IsHighlighted { get; set; }

    public string Summary => $"{Name}\n{Strings.Format(Strings.SystemCount, Count)}{(Mark is { } mark ? $"\n{mark.Text}" : "")}";
}

/// <summary>Says whose the colours on a map are: everybody who holds a system that is in view, those with the most first. Whoever stands out stays in it, so that this can be ended.</summary>
public sealed partial class OwnerKey(MapNavigator navigator, Lenses lenses, MapWorkspace maps, WorldData world, Situation situation) : ObservableObject
{
    private readonly Dictionary<long, OwnerKeyItem> _made = [];
    private (MapCamera Camera, SKSize View, MapGeometry Geometry, ImmutableArray<GroundMark> Ground, ImmutableArray<LensValue> Values)? _seen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasItems))]
    public partial IReadOnlyList<OwnerKeyItem> Items { get; private set; } = [];

    public bool HasItems => Items.Count > 0;

    /// <summary>How many owners have a system in view.</summary>
    [ObservableProperty]
    public partial int InView { get; private set; }

    /// <summary>The map may look at another place. Costs next to nothing if it does not.</summary>
    public void Follow()
    {
        // While it moves by itself it is only on the way.
        if (!navigator.Moving && _seen is { } seen && seen != Now)
        {
            Refresh();
        }
    }

    /// <summary>The owners, their names or their logos may be others.</summary>
    public void Refresh()
    {
        _seen = Now;
        var items = new List<OwnerKeyItem>();
        foreach (var here in lenses.Owned().GroupBy(claim => claim.Owner!.Value))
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

    /// <summary>The map says nothing about owners, or nobody sees it.</summary>
    public void Clear() => (_seen, Items, InView) = (null, [], 0);

    private (MapCamera, SKSize, MapGeometry, ImmutableArray<GroundMark>, ImmutableArray<LensValue>) Now => (navigator.Camera, navigator.View, navigator.Geometry, navigator.Lens.Ground, navigator.Lens.Values);
}

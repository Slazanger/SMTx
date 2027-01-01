using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.Core.Maps;
using SMTx.Core.Universe;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>One kind of conflict: its tab, its summary in the overview, and how the map shows it.</summary>
public abstract class ConflictPart(ConflictTab tab, WorldParts source, WorldData world, MapWorkspace maps, Navigation navigation) : ObservableObject
{
    public ConflictTab Tab { get; } = tab;

    /// <summary>The data it is made of.</summary>
    public WorldParts Source { get; } = source;

    /// <summary>Everything there is, whatever the filters leave out.</summary>
    public abstract IReadOnlyList<ConflictItem> All { get; }

    /// <summary>The server has not answered yet.</summary>
    public abstract bool IsUnknown { get; }

    protected WorldData World { get; } = world;

    protected MapWorkspace Maps { get; } = maps;

    protected Navigation Navigation { get; } = navigation;

    /// <summary>Why there is nothing, if there is nothing.</summary>
    protected string Missing => WhyNone(World, IsUnknown);

    public static string WhyNone(WorldData world, bool isUnknown) => isUnknown || !world.HasInternet ? WorldText.WhyUnknown(world) : Strings.NothingNow;

    /// <summary>Its data is different now.</summary>
    public abstract void Refresh();

    /// <summary>More names and pictures are known.</summary>
    public virtual void OnNamesChanged()
    {
    }

    /// <summary>Some time went by.</summary>
    public virtual void TellTime()
    {
    }

    public abstract ConflictSummary Summarise();

    /// <summary>The map's own way to show it.</summary>
    public abstract MapLook Highlight(MapLook look);

    /// <summary>Takes back only what <see cref="Highlight"/> changes. The player may have chosen something else for the rest.</summary>
    public abstract MapLook EndHighlight(MapLook look, MapLook before);

    /// <summary>The new list, with the old items for those that say the same.</summary>
    protected static IReadOnlyList<T> KeepItems<T>(IReadOnlyList<T> before, IEnumerable<T> now)
        where T : ConflictItem
    {
        var known = before.ToDictionary(item => item.Key);
        return Lists.Keep(before, [.. now.DistinctBy(item => item.Key).Select(item => known.GetValueOrDefault(item.Key) ?? item)]);
    }

    protected static string Counts(IEnumerable<(string Name, int Count)> counts) => string.Join(" · ", counts.Select(count => $"{count.Name}: {count.Count}"));

    /// <param name="missing">Why there is nothing. Null if there is something, and the text says what.</param>
    protected ConflictSummary Summarise(string name, string icon, string look, int count, string? missing, string text) =>
        new(Tab, name, icon, look, IsUnknown ? "–" : count.ToString(Strings.Culture), missing ?? text);

    protected string RegionOf(SystemId system) => Maps.Data.Find(system) is { } known ? Maps.Data[known.Region].Name.In(Maps.Language) : "";

    protected RelayCommand ShowRegionOf(SystemId system)
    {
        var region = Maps.Data.Find(system)?.Region;
        return new(() => Navigation.ShowRegion(region!.Value), () => region is not null);
    }
}

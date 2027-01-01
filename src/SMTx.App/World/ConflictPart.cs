using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.Core.Maps;
using SMTx.Core.Universe;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>One kind of conflict: its tab, its summary in the overview, and how it is shown on the map.</summary>
public abstract class ConflictPart(ConflictTab tab, WorldParts source, WorldData world, MapWorkspace maps, Navigation navigation) : ObservableObject
{
    public ConflictTab Tab { get; } = tab;

    /// <summary>The data that this part is based on.</summary>
    public WorldParts Source { get; } = source;

    /// <summary>All conflicts of this kind, regardless of the filters.</summary>
    public abstract IReadOnlyList<ConflictItem> All { get; }

    /// <summary>The server has not answered yet.</summary>
    public abstract bool IsUnknown { get; }

    protected WorldData World { get; } = world;

    protected MapWorkspace Maps { get; } = maps;

    protected Navigation Navigation { get; } = navigation;

    /// <summary>Why the list is empty, for when it is.</summary>
    protected string Missing => WhyNone(World, IsUnknown);

    public static string WhyNone(WorldData world, bool isUnknown) => isUnknown || !world.HasInternet ? WorldText.WhyUnknown(world) : Strings.NothingNow;

    /// <summary>Called when the data has changed.</summary>
    public abstract void Refresh();

    /// <summary>Called when more names and pictures have been loaded.</summary>
    public virtual void OnNamesChanged()
    {
    }

    /// <summary>Called as time passes.</summary>
    public virtual void UpdateTime()
    {
    }

    public abstract ConflictSummary Summarise();

    /// <summary>The look that highlights this kind of conflict on the map.</summary>
    public abstract MapLook Highlight(MapLook look);

    /// <summary>Undoes only what <see cref="Highlight"/> changes. The player may have changed the rest.</summary>
    public abstract MapLook EndHighlight(MapLook look, MapLook before);

    /// <summary>The new list, reusing the old items whose content is the same.</summary>
    protected static IReadOnlyList<T> KeepItems<T>(IReadOnlyList<T> before, IEnumerable<T> now)
        where T : ConflictItem
    {
        var known = before.ToDictionary(item => item.Key);
        return Lists.Keep(before, [.. now.DistinctBy(item => item.Key).Select(item => known.GetValueOrDefault(item.Key) ?? item)]);
    }

    protected static string Counts(IEnumerable<(string Name, int Count)> counts) => string.Join(" · ", counts.Select(count => $"{count.Name}: {count.Count}"));

    /// <param name="missing">Why there are no conflicts. Null if there are any, and then the text describes them.</param>
    protected ConflictSummary Summarise(string name, string icon, string look, int count, string? missing, string text) =>
        new(Tab, name, icon, look, IsUnknown ? "–" : count.ToString(Strings.Culture), missing ?? text);

    protected string RegionOf(SystemId system) => Maps.Data.Find(system) is { } known ? Maps.Data[known.Region].Name.In(Maps.Language) : "";

    protected RelayCommand ShowRegionOf(SystemId system)
    {
        var region = Maps.Data.Find(system)?.Region;
        return new(() => Navigation.ShowRegion(region!.Value), () => region is not null);
    }
}

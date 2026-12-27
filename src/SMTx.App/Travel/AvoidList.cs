using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Core.Maps;

namespace SMTx.App.Travel;

/// <summary>The systems, constellations and regions that routes and jumps go around, for the panels that show them.</summary>
internal static class AvoidList
{
    public static IReadOnlyList<StopItem> Make(RouteService routes, MapWorkspace maps, Navigation navigation)
    {
        var avoided = routes.Settings.Avoided ?? [];
        return StopList.Make(avoided, NameOf, KindOf, Show, null, i => routes.Avoid(avoided[i], false));

        string NameOf(int id) => maps.Data.Find(new SystemId(id))?.Name.In(maps.Language)
            ?? maps.Data.Constellations.FirstOrDefault(constellation => constellation.Id.Value == id)?.Name.In(maps.Language)
            ?? maps.Data.Regions.FirstOrDefault(region => region.Id.Value == id)?.Name.In(maps.Language) ?? Strings.UnknownName;

        string KindOf(int id) => maps.Data.Find(new SystemId(id)) is not null ? maps.Place(new(id))
            : maps.Data.Regions.Any(region => region.Id.Value == id) ? Strings.Region : Strings.Constellation;

        void Show(int id)
        {
            if (maps.Data.Find(new SystemId(id)) is { } system)
            {
                navigation.ShowSystem(system.Id);
            }
            else if (maps.Data.Regions.Any(region => region.Id.Value == id))
            {
                navigation.ShowRegion(new(id));
            }
            else
            {
                navigation.ShowConstellation(new(id));
            }
        }
    }
}

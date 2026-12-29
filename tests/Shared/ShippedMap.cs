using SMTx.Core.Characters;
using SMTx.Core.Maps;
using SMTx.Core.Ships;

namespace SMTx.Tests.Shared;

/// <summary>The real map, ship and implant data, read from the checkout.</summary>
internal static class ShippedMap
{
    public static MapData Load()
    {
        using var stream = Open("map.json");
        return MapDataFile.Read(stream);
    }

    public static ShipData LoadShips()
    {
        using var stream = Open("ships.json");
        return ShipData.Read(stream);
    }

    public static ImplantData LoadImplants()
    {
        using var stream = Open("implants.json");
        return ImplantData.Read(stream);
    }

    private static FileStream Open(string name) => File.OpenRead(Path.Combine(ProjectFile.FindRoot(), "data", name));
}

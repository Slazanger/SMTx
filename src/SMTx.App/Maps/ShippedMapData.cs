using SMTx.Core.Characters;
using SMTx.Core.Maps;
using SMTx.Core.Ships;

namespace SMTx.App.Maps;

/// <summary>The map, ship and implant data that is built into the app.</summary>
public static class ShippedMapData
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

    private static Stream Open(string name) =>
        typeof(ShippedMapData).Assembly.GetManifestResourceStream(name) ?? throw new InvalidDataException($"The app was built without {name}.");
}

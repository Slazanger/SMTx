using SMTx.Core.Maps;

namespace SMTx.App.Maps;

/// <summary>The map data that is built into the app.</summary>
public static class ShippedMapData
{
    public static MapData Load()
    {
        using var stream = typeof(ShippedMapData).Assembly.GetManifestResourceStream("map.json")
            ?? throw new InvalidDataException("The app was built without its map data.");
        return MapDataFile.Read(stream);
    }
}

using SMTx.Core.Maps;

namespace SMTx.Tests.Shared;

/// <summary>The real map data, read from the checkout.</summary>
internal static class ShippedMap
{
    public static MapData Load()
    {
        using var stream = File.OpenRead(Path.Combine(ProjectFile.FindRoot(), "data", "map.json"));
        return MapDataFile.Read(stream);
    }
}

namespace SMTx.Map;

/// <summary>Permanent things in a system that the map can mark. Which of them are shown is the player's choice.</summary>
[Flags]
public enum SystemMarkers
{
    None = 0,
    IceBelts = 1,
    JoveObservatories = 2,
    PointsOfInterest = 4,
    Invasion = 8,
    BlueStars = 16,
    All = IceBelts | JoveObservatories | PointsOfInterest | Invasion | BlueStars,
}

/// <summary>A small picture on the bottom edge of a system, the most telling first.</summary>
public enum MarkerIcon
{
    MarketHub,
    PointOfInterest,
    JoveGate,
    Triglavian,
    Edencom,
    JoveObservatory,
    BlueStar,
    IceBelt,
}

/// <summary>What the player has chosen to see on the map.</summary>
/// <param name="TrueSecurity">Darken null security by its exact value. Without effect while <paramref name="SimpleSecurity"/> is on.</param>
/// <param name="SimpleSecurity">Three colours only: high, low and null security.</param>
/// <param name="RegionNames">Large names behind the systems of the whole map, when zoomed in. Without them, regions only have names on the universe.</param>
public sealed record MapOptions(
    SystemMarkers Markers = SystemMarkers.All,
    bool TrueSecurity = true,
    bool SimpleSecurity = true,
    bool ConstellationBorders = false,
    bool RegionNames = true);

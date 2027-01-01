using SMTx.Map;

namespace SMTx.App.Settings;

/// <summary>What the maps show besides the systems. It belongs to the workspace, so each one can have its own.</summary>
/// <param name="RegionNames">The large names behind the systems.</param>
/// <param name="Fleet">The members of the fleet.</param>
/// <param name="Range">Mark the systems within jump range of the active character's ship.</param>
/// <param name="Homes">Mark the systems with the characters' home stations.</param>
/// <param name="Clones">The same for their jump clones.</param>
public sealed record MapLayers(
    SystemMarkers Markers = SystemMarkers.All,
    bool ConstellationBorders = false,
    bool RegionNames = true,
    bool CharacterNames = true,
    bool OfflineCharacters = true,
    bool Fleet = true,
    bool Bridges = true,
    bool Holes = true,
    bool Beacons = true,
    bool Range = false,
    bool Homes = false,
    bool Clones = false)
{
    /// <summary>A copy with some markers turned on or off.</summary>
    public MapLayers With(SystemMarkers markers, bool isOn) => this with { Markers = isOn ? Markers | markers : Markers & ~markers };
}

using SMTx.Map;

namespace SMTx.App.Settings;

/// <summary>What is on the maps besides the systems. It belongs to the workspace, so each can have its own.</summary>
/// <param name="RegionNames">The large ones behind the systems.</param>
/// <param name="Fleet">The members of the fleet.</param>
/// <param name="Range">Mark what the ship of the active character reaches.</param>
/// <param name="Homes">Mark the systems with the home stations of the characters.</param>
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
    /// <summary>The same with some markers on or off.</summary>
    public MapLayers With(SystemMarkers markers, bool isOn) => this with { Markers = isOn ? Markers | markers : Markers & ~markers };
}

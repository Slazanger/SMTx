namespace SMTx.App.Settings;

/// <summary>How fleet members are shown on the map.</summary>
/// <param name="Ships">Show the ship after each name.</param>
/// <param name="Names">If a system has more members than this, only their number is shown.</param>
public sealed record FleetSettings(bool Ships = false, int Names = FleetSettings.DefaultNames)
{
    public const int DefaultNames = 5, MinNames = 1, MaxNames = 30;
}

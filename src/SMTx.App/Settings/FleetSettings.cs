namespace SMTx.App.Settings;

/// <summary>How the members of the fleet look on the map.</summary>
/// <param name="Ships">Put the ship behind each name.</param>
/// <param name="Names">With more members in a system than this, only their number is shown.</param>
public sealed record FleetSettings(bool OnMap = true, bool Ships = false, int Names = FleetSettings.UsualNames)
{
    public const int UsualNames = 5, FewestNames = 1, MostNames = 30;
}

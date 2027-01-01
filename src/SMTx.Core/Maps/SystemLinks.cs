using System.Globalization;
using SMTx.Core.Routes;

namespace SMTx.Core.Maps;

/// <summary>How other places refer to a system. They all use the English names or the ID.</summary>
public static class SystemLinks
{
    public static Uri Dotlan(SolarSystem system, Region region) => new($"https://evemaps.dotlan.net/map/{Part(region.Name)}/{Part(system.Name)}");

    /// <summary>
    /// A way with a jump drive in Dotlan's own planner, with every stop, so that it does not choose other ones. Its digits are the levels of Jump Drive Calibration,
    /// Jump Fuel Conservation and Jump Freighters, and without all three it shows nothing.
    /// </summary>
    /// <param name="skill">The level of Jump Drive Calibration.</param>
    public static Uri Dotlan(JumpRoute route, MapData data, JumpClass ship, int skill, JumpFuel fuel)
    {
        // Dotlan wants one ship. All of a class jump equally far and burn equally much, so any of them does.
        string name = ship switch
        {
            JumpClass.Supercapital => "Avatar",
            JumpClass.Capital => "Archon",
            JumpClass.CommandCarrier => "Salvation",
            JumpClass.LancerDreadnought => "Bane",
            JumpClass.BlackOps => "Redeemer",
            JumpClass.Ansiblex => "Jump_Bridge",
            _ => fuel.Industrial.ToString(),
        };
        string stops = string.Join(':', route.Steps.Select(step => Part(data[step.System].Name)));
        return new(string.Create(CultureInfo.InvariantCulture, $"https://evemaps.dotlan.net/jump/{name},{skill}{fuel.Conservation}{fuel.Freighters}/{stops}"));
    }

    public static Uri ZKillboard(SystemId system) => new(string.Create(CultureInfo.InvariantCulture, $"https://zkillboard.com/system/{system.Value}/"));

    /// <summary>Pasted into the game's chat or notes, this becomes a link to the system. 5 is the game's type for solar systems.</summary>
    public static string InGame(SolarSystem system) =>
        string.Create(CultureInfo.InvariantCulture, $"<url=showinfo:5//{system.Id.Value}>{system.Name.English}</url>");

    private static string Part(LocalizedName name) => Uri.EscapeDataString(name.English.Replace(' ', '_'));
}

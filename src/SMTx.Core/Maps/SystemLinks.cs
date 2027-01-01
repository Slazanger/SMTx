using System.Globalization;
using SMTx.Core.Routes;

namespace SMTx.Core.Maps;

/// <summary>How other sites and tools refer to a system. They all use the English name or the ID.</summary>
public static class SystemLinks
{
    public static Uri Dotlan(SolarSystem system, Region region) => new($"https://evemaps.dotlan.net/map/{Part(region.Name)}/{Part(system.Name)}");

    /// <summary>
    /// A jump route in Dotlan's own planner, with every stop, so that Dotlan does not choose different ones. The digits in the link are the levels of
    /// Jump Drive Calibration, Jump Fuel Conservation and Jump Freighters. Dotlan shows nothing unless all three are there.
    /// </summary>
    /// <param name="skill">The level of Jump Drive Calibration.</param>
    public static Uri Dotlan(JumpRoute route, MapData data, JumpClass ship, int skill, JumpFuel fuel)
    {
        // Dotlan needs a specific ship. All ships of a class have the same range and fuel use, so any of them will do.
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

    /// <summary>Becomes a link to the system when pasted into the game's chat or notes. 5 is the game's type ID for solar systems.</summary>
    public static string InGame(SolarSystem system) =>
        string.Create(CultureInfo.InvariantCulture, $"<url=showinfo:5//{system.Id.Value}>{system.Name.English}</url>");

    private static string Part(LocalizedName name) => Uri.EscapeDataString(name.English.Replace(' ', '_'));
}

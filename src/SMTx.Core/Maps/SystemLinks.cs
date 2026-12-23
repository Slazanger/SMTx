using System.Globalization;

namespace SMTx.Core.Maps;

/// <summary>How other places refer to a system. They all use the English names or the ID.</summary>
public static class SystemLinks
{
    public static Uri Dotlan(SolarSystem system, Region region) => new($"https://evemaps.dotlan.net/map/{Part(region.Name)}/{Part(system.Name)}");

    public static Uri ZKillboard(SystemId system) => new(string.Create(CultureInfo.InvariantCulture, $"https://zkillboard.com/system/{system.Value}/"));

    /// <summary>Pasted into the game's chat or notes, this becomes a link to the system. 5 is the game's type for solar systems.</summary>
    public static string InGame(SolarSystem system) =>
        string.Create(CultureInfo.InvariantCulture, $"<url=showinfo:5//{system.Id.Value}>{system.Name.English}</url>");

    private static string Part(LocalizedName name) => Uri.EscapeDataString(name.English.Replace(' ', '_'));
}

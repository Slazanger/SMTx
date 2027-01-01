using SMTx.Core.Maps;
using SMTx.Tests.Shared;

namespace SMTx.Core.Tests.Maps;

/// <summary>Checks <c>data/map.json</c>, the file that players get.</summary>
public sealed class ShippedMapDataTests
{
    private static readonly MapData Map = ShippedMap.Load();

    [Fact]
    public void Every_region_SMT_shows_is_there()
    {
        var shown = Map.Regions.Where(r => !r.Hidden).ToList();

        // SMT's 66 real regions, plus Exordium, which SMT does not have. SMT's two warzone maps are filters, not regions.
        Assert.Equal(67, shown.Count);
        Assert.Equal(27, Map.Systems.Count(s => s.Region == new RegionId(10000070)));
        Assert.Equal(["A821-A", "J7HZ-F", "UUA-F4"], Map.Regions.Where(r => r.Hidden).Select(r => r.Name.English).Order(StringComparer.Ordinal));
        Assert.Equal(5255, Map.Systems.Count(s => !Map[s.Region].Hidden));
    }

    [Fact]
    public void Jita_is_right()
    {
        var jita = Map[new SystemId(30000142)];

        Assert.Equal(["Jita", "Jita", "Jita", "Jita", "ジタ", "지타", "Jita", "吉他"], Enum.GetValues<NameLanguage>().Select(jita.Name.In));
        Assert.Equal("The Forge", Map[jita.Region].Name.English);
        Assert.Equal("0.9", jita.Security.ToShortText());
        Assert.True(jita.NpcStations > 0);
        Assert.Contains(new Gate(jita.Id, new(30000144)), Map.Gates); // Perimeter
    }

    [Fact]
    public void Stations_have_the_names_that_EVE_gives_them()
    {
        Assert.All(Map.Systems, system => Assert.Equal(system.NpcStations, Map.StationsIn(system.Id).Count()));
        Assert.Contains("Jita IV - Moon 4 - Caldari Navy Assembly Plant", Names(30000142));
        Assert.Contains("Luminaire VII (Caldari Prime) - Moon 6 - Federation Navy Assembly Plant", Names(30004967));

        var trade = Map.StationsIn(new(30000142)).Single(station => station.Id == 60003760);
        Assert.Equal(["Cloning", "Repair Facilities", "Factory"], trade.Operation.Services.Take(3).Select(name => name.English));

        static IEnumerable<string> Names(int system) => Map.StationsIn(new(system)).Select(station => station.NameIn(NameLanguage.English, Map[station.System].Name));
    }

    [Fact]
    public void Distances_come_from_real_positions()
    {
        double distance = Map[new SystemId(30000142)].Position.LightYearsTo(Map[new SystemId(30002187)].Position);

        Assert.InRange(distance, 5, 60); // Jita to Amarr
    }

    [Fact]
    public void A_system_renamed_by_CCP_keeps_its_observatory() =>
        Assert.True(Map[new SystemId(30002960)].Features.HasFlag(SystemFeatures.JoveObservatory));

    [Fact]
    public void Blue_stars_are_where_SMT_has_them()
    {
        Assert.Equal(167, Map.Systems.Count(s => s.Features.HasFlag(SystemFeatures.BlueStar)));
        Assert.True(Map.Systems.Single(s => s.Name.English == "0-HDC8").Features.HasFlag(SystemFeatures.BlueStar));
    }
}

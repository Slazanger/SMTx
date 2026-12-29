using System.Text;
using SMTx.Core.Maps;

namespace SMTx.Core.Tests.Maps;

public sealed class MapDataFileTests
{
    [Fact]
    public void Everything_survives_being_written_and_read()
    {
        var system = new SolarSystem(new(3), new("Älpha", new Translations("Alfa", "Alfa-es", "Alpha-fr", "アルファ", "알파", "Альфа", "吉他")), new(2), new(1), new(-0.123456), new(-8.851079259998058e16, 2, 3), new(6.985, -7.19),
            4, SystemFeatures.IceBelt | SystemFeatures.JoveGate | SystemFeatures.BlueStar, InvasionOutcome.EdencomFortress);
        var factory = new StationOperation(7, new("Factory"), [new("Repair Facilities"), new("Cloning", new Translations(Chinese: "克隆"))]);
        var before = new MapData(
            new("20260101T000000Z", 42),
            [new Region(new(1), new("Home", new Translations(Chinese: "家")), Hidden: true)],
            [new Constellation(new(2), LocalizedName.Create("Cradle", new(Chinese: "Cradle", Korean: "")), new(1))],
            [system, system with { Id = new(5), Name = new("B-R5RB") }],
            [new Gate(new(3), new(5))],
            [new PointOfInterest(new(3), PointOfInterestKind.Monument, new("A \"quoted\" place"))],
            stations:
            [
                new NpcStation(60, new(3), 4, 2, new("Navy", new Translations(Chinese: "海军")), factory),
                new NpcStation(61, new(5), 0, 0, new("Navy", new Translations(Chinese: "海军")), factory, SaysOperation: false, new("Prime")),
            ]);

        using var stream = new MemoryStream();
        MapDataFile.Write(stream, before);
        stream.Position = 0;
        var after = MapDataFile.Read(stream);

        Assert.Equal(before.Source, after.Source);
        Assert.Equal(before.Regions, after.Regions);
        Assert.Equal(before.Systems, after.Systems);
        Assert.Equal(before.Gates, after.Gates);
        Assert.Equal(before.PointsOfInterest, after.PointsOfInterest);
        Assert.All(after.Stations, station => Assert.Equal(factory.Services, station.Operation.Services));
        Assert.Equal(before.Stations, after.Stations.Select(station => station with { Operation = station.Operation with { Services = factory.Services } }));

        // A name that is the same in every language is stored once, and reads the same.
        Assert.Null(after.Constellations[0].Name.Others);
        Assert.Equal("Cradle", after.Constellations[0].Name.In(NameLanguage.Chinese));
    }

    [Fact]
    public void A_newer_format_is_refused()
    {
        const string Json = """{"format":999,"release":"x","build":1,"regions":[],"constellations":[],"systems":[],"gates":[],"pointsOfInterest":[]}""";

        var error = Assert.Throws<InvalidDataException>(() => MapDataFile.Read(new MemoryStream(Encoding.UTF8.GetBytes(Json))));
        Assert.Contains("999", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_gate_to_an_unknown_system_is_refused() =>
        Assert.Throws<InvalidDataException>(() => new MapData(new("x", 1), [], [], [], [new Gate(new(1), new(2))], []));
}

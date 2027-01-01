using System.Collections.Immutable;
using SMTx.Core.Maps;
using SMTx.Core.Ships;

namespace SMTx.DataGen.Tests;

public sealed class MapBuilderTests
{
    private static readonly AuthoredData NoAuthored = new(
        new Dictionary<int, string>(), new Dictionary<int, string>(), new Dictionary<int, string>(), new Dictionary<int, string>(),
        new Dictionary<int, (string, InvasionOutcome)>(), [], new Dictionary<int, (string, PlanePosition)>(), new Dictionary<int, (string, string)>(), [], new Dictionary<int, LocalizedName>(), [], [],
        new Dictionary<int, (string, string)>(), new Dictionary<int, (string, string)>());

    private static readonly Export SmallExport = new(
        "20260101T000000Z",
        42,
        [new(10, new("Home", Zh: "家"), 500), new(11, new("Wormholes"))],
        [new(20, 10, new("Cradle")), new(21, 11, new("Deep"))],
        [
            new(30_000_001, 20, 10, new("Alpha", Zh: "甲"), 0.9, new(1, 2, 3), 1.496e12, new(2e15, 5e15)),
            new(30_000_002, 20, 10, new("Beta"), -0.2, new(4, 5, 6), 1, new(8e15, 5e15)),
            new(31_000_001, 21, 11, new("J000001"), -1, new(0, 0, 0), 1),
        ],
        [new(30_000_002, new(30_000_001), new(7, 8, 9)), new(30_000_001, new(30_000_002), new(1, 1, 1))],
        [new(60, 30_000_001, 100, 7, true, 40, 4, 2), new(61, 30_000_001, 100, 7, false, 41, 9)],
        [new(30_000_001, 6), new(30_000_002, 3801), new(31_000_001, 3801)],
        [new(500, new("Us", Zh: "我们"))],
        [new(25, 6, new("Frigate")), new(18, 25, new("Rock")), new(72, 7, new("Smart Bomb")), new(300, 20, new("Cyberimplant")), new(303, 20, new("Booster"))],
        [new(587, 25, new("Rifter", Zh: "裂谷级"), true), new(588, 25, new("Unfinished"), false), new(34, 18, new("Ore"), true), new(3977, 72, new("Small Bomb"), true),
            new(9899, 300, new("Ocular Filter", Zh: "眼部过滤器"), true), new(9900, 300, new("Old Filter"), false), new(15000, 303, new("Drug"), true)],
        [new(100, new("Our Navy", Zh: "我们的海军"))],
        [new(7, new("Factory", Zh: "工厂"), [1, 2, 3])],
        [new(1, new("Gambling")), new(2, new("Market")), new(3, new("Cloning"))],
        [new(9899, [new(277, 1), new(331, 1)]), new(9900, [new(331, 2)]), new(15000, [new(1087, 1)]), new(34)]);

    [Fact]
    public void Ships_are_the_published_types_of_the_ship_category()
    {
        var data = ShipBuilder.Build(SmallExport, NoAuthored with { ShipNicknames = [(587, "Rifter", "rifty")] });
        var ship = Assert.Single(data.Ships);
        Assert.Equal([3977], data.Smartbombs);

        Assert.Equal(("Rifter", "裂谷级", "Frigate"), (ship.Name.English, ship.Name.In(NameLanguage.Chinese), ship.Class.English));
        Assert.Equal(["rifty"], ship.Nicknames);
        Assert.Throws<DataGenException>(() => ShipBuilder.Build(SmallExport with { Groups = [] }, NoAuthored));
        Assert.Throws<DataGenException>(() => ShipBuilder.Build(SmallExport, NoAuthored with { ShipNicknames = [(587, "Slasher", "rifty")] }));
    }

    [Fact]
    public void What_else_can_be_lost_is_kept_apart_and_a_type_can_differ_from_the_icon_of_its_group()
    {
        var export = SmallExport with
        {
            Groups = [.. SmallExport.Groups, new(1657, 65, new("Citadel")), new(1025, 46, new("Orbital Infrastructure"))],
            Types = [.. SmallExport.Types, new(35832, 1657, new("Astrahus"), true), new(35833, 1657, new("Fortizar"), true), new(35839, 1657, new("Unfinished"), false), new(2233, 1025, new("Customs Office"), false)],
        };
        var authored = NoAuthored with
        {
            GroupIcons = new Dictionary<int, (string, string)> { [25] = ("Frigate", "frigate"), [1657] = ("Citadel", "large") },
            TypeIcons = new Dictionary<int, (string, string)> { [35832] = ("Astrahus", "medium") },
        };
        var data = ShipBuilder.Build(export, authored);

        Assert.Equal("frigate", Assert.Single(data.Ships).Icon);
        Assert.Equal([(35832, "medium"), (35833, "large"), (2233, null)], data.Others.Select(other => (other.Id.Value, other.Icon)));
        Assert.Throws<DataGenException>(() => ShipBuilder.Build(SmallExport, authored)); // there is no such group

        using var file = new MemoryStream();
        data.Write(file);
        file.Position = 0;
        var read = ShipData.Read(file);
        Assert.Equal(["Customs Office", "Astrahus", "Fortizar"], read.Others.Select(other => other.Name.English));
        Assert.Equal(("medium", "Citadel"), (read.Others[1].Icon, read.Others[1].Class.English));
    }

    [Fact]
    public void Implants_are_what_has_a_slot_in_a_head()
    {
        var data = ImplantBuilder.Build(SmallExport);
        Assert.Equal([(9899, 1), (9900, 2)], data.All.Select(implant => (implant.Id.Value, implant.Slot)).Order());
        Assert.Equal("眼部过滤器", data.Find(new(9899))!.Name.In(NameLanguage.Chinese));
        Assert.Throws<DataGenException>(() => ImplantBuilder.Build(SmallExport with { Dogma = [] }));
    }

    [Fact]
    public void Wormhole_space_is_left_out()
    {
        var map = MapBuilder.Build(SmallExport, NoAuthored).Map;

        Assert.Equal([30_000_001, 30_000_002], map.Systems.Select(s => s.Id.Value));
        Assert.Equal("Home", Assert.Single(map.Regions).Name.English);
        Assert.Equal("Cradle", Assert.Single(map.Constellations).Name.English);
    }

    [Fact]
    public void Plane_positions_are_scaled_and_point_down()
    {
        var system = MapBuilder.Build(SmallExport, NoAuthored).Map[new SystemId(30_000_001)];

        Assert.Equal(new PlanePosition(2, -5), system.Schematic);
        Assert.Equal(new SpacePosition(1, 2, 3), system.Position);
        Assert.Equal(2, system.NpcStations);
    }

    [Fact]
    public void Stations_are_named_as_in_the_game()
    {
        var map = MapBuilder.Build(SmallExport, NoAuthored).Map;
        Assert.Equal(["Alpha IV - Moon 2 - Our Navy Factory", "Alpha IX - Our Navy"], Names(map, NameLanguage.English));
        Assert.Equal(["甲 IV - 卫星 2 - 我们的海军 工厂", "甲 IX - 我们的海军"], Names(map, NameLanguage.Chinese));

        var named = NoAuthored with { StationPlaces = new Dictionary<int, LocalizedName> { [41] = new("Alpha Prime") } };
        Assert.Equal("Alpha Prime - Our Navy", Names(MapBuilder.Build(SmallExport, named).Map, NameLanguage.English)[1]);

        Assert.Throws<DataGenException>(() => MapBuilder.Build(SmallExport, NoAuthored with { StationPlaces = new Dictionary<int, LocalizedName> { [99] = new("Nowhere") } }));
        Assert.Throws<DataGenException>(() => MapBuilder.Build(SmallExport with { Corporations = [] }, NoAuthored));
        Assert.Throws<DataGenException>(() => MapBuilder.Build(SmallExport with { Operations = [] }, NoAuthored));

        static string[] Names(MapData map, NameLanguage language) => [.. map.StationsIn(new(30_000_001)).Select(station => station.NameIn(language, map[station.System].Name))];
    }

    [Fact]
    public void Stations_offer_the_chosen_services_in_the_chosen_order()
    {
        var chosen = NoAuthored with { StationServices = [(3, "Cloning"), (2, "Market")] };
        Assert.All(MapBuilder.Build(SmallExport, chosen).Map.Stations, station => Assert.Equal(["Cloning", "Market"], station.Operation.Services.Select(name => name.English)));
        Assert.Throws<DataGenException>(() => MapBuilder.Build(SmallExport, NoAuthored with { StationServices = [(3, "Market")] }));
        Assert.Throws<DataGenException>(() => MapBuilder.Build(SmallExport, NoAuthored with { StationServices = [(4, "Bar")] }));
    }

    [Fact]
    public void Regions_know_their_faction_and_systems_their_size()
    {
        var map = MapBuilder.Build(SmallExport, NoAuthored).Map;

        Assert.Equal(new LocalizedName("Us", new Translations(Chinese: "我们")), map.Regions[0].Faction);
        Assert.Equal(10, map.Systems[0].RadiusAu);
        Assert.Throws<DataGenException>(() => MapBuilder.Build(SmallExport with { Factions = [] }, NoAuthored));

        var corrected = NoAuthored with { RegionFactions = new Dictionary<int, (string, string)> { [10] = ("Home", "Them") } };
        var export = SmallExport with { Factions = [.. SmallExport.Factions, new(501, new("Them"))] };
        Assert.Equal("Them", MapBuilder.Build(export, corrected).Map.Regions[0].Faction?.English);
        Assert.Throws<DataGenException>(() => MapBuilder.Build(SmallExport, corrected));
    }

    [Fact]
    public void Blue_stars_are_known_by_their_type()
    {
        var map = MapBuilder.Build(SmallExport, NoAuthored).Map;

        Assert.Equal([SystemFeatures.None, SystemFeatures.BlueStar], map.Systems.Select(s => s.Features));
        Assert.Throws<DataGenException>(() => MapBuilder.Build(SmallExport with { Stars = [new(30_000_001, 6)] }, NoAuthored));
    }

    [Fact]
    public void A_pair_of_stargates_is_one_gate() =>
        Assert.Equal(new Gate(new(30_000_001), new(30_000_002)), Assert.Single(MapBuilder.Build(SmallExport, NoAuthored).Map.Gates));

    [Fact]
    public void Each_end_of_a_gate_has_its_place()
    {
        var map = MapBuilder.Build(SmallExport, NoAuthored).Map;

        Assert.Equal(new Stargate(new(30_000_002), new(30_000_001), new(7, 8, 9)), Assert.Single(map.StargatesIn(new(30_000_002))));
        Assert.Equal("我们", map.Find(new FactionId(500))?.Name.In(NameLanguage.Chinese));
    }

    [Fact]
    public void A_stargate_with_no_way_back_is_an_error() =>
        Assert.Throws<DataGenException>(() => MapBuilder.Build(SmallExport with { Stargates = [new(30_000_002, new(30_000_001), new(7, 8, 9))] }, NoAuthored));

    [Fact]
    public void An_authored_ID_that_is_not_on_the_map_is_an_error()
    {
        var authored = NoAuthored with { IceBelts = new Dictionary<int, string> { [31_000_001] = "J000001" } };

        var error = Assert.Throws<DataGenException>(() => MapBuilder.Build(SmallExport, authored));
        Assert.Contains("31000001", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_maps_of_the_warzones_come_from_their_own_file()
    {
        ImmutableArray<PlanePosition> area = [new(0, 0), new(2, 0), new(1, 2)];
        var authored = NoAuthored with { Frontlines = [(30_000_001, "Alpha", Warzone.AmarrMinmatar, new(1, 1), area), (30_000_002, "Beta", Warzone.AmarrMinmatar, new(5, 1), [])] };

        var warzone = Assert.Single(MapBuilder.Build(SmallExport, authored).Map.Warzones);

        Assert.Equal(Warzone.AmarrMinmatar, warzone.Zone);
        Assert.Equal([(30_000_001, new PlanePosition(1, 1), true), (30_000_002, new PlanePosition(5, 1), false)], warzone.Places.Select(place => (place.System.Value, place.Place, place.IsInside)));
        Assert.Throws<DataGenException>(() => MapBuilder.Build(SmallExport, authored with { Frontlines = [.. authored.Frontlines, authored.Frontlines[0]] }));
        Assert.Throws<DataGenException>(() => MapBuilder.Build(SmallExport, authored with { Frontlines = [(31_000_001, "J000001", Warzone.AmarrMinmatar, new(1, 1), area)] }));
    }

    [Fact]
    public void A_renamed_system_still_matches_and_is_reported()
    {
        var authored = NoAuthored with { IceBelts = new Dictionary<int, string> { [30_000_001] = "Old name" } };

        var (map, notes) = MapBuilder.Build(SmallExport, authored);

        Assert.Equal(SystemFeatures.IceBelt, map[new SystemId(30_000_001)].Features);
        Assert.Contains("Old name", Assert.Single(notes), StringComparison.Ordinal);
    }

    [Fact]
    public void A_system_without_a_plane_position_needs_a_correction()
    {
        var export = SmallExport with { Systems = [SmallExport.Systems[0], SmallExport.Systems[1] with { Position2D = null }] };
        Assert.Throws<DataGenException>(() => MapBuilder.Build(export, NoAuthored));

        var authored = NoAuthored with { LayoutCorrections = new Dictionary<int, (string, PlanePosition)> { [30_000_002] = ("Beta", new(1, 1)) } };
        Assert.Equal(new PlanePosition(1, 1), MapBuilder.Build(export, authored).Map[new SystemId(30_000_002)].Schematic);
    }
}

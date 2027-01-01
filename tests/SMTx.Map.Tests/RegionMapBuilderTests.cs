using SkiaSharp;
using SMTx.Core.Maps;

namespace SMTx.Map.Tests;

public sealed class RegionMapBuilderTests
{
    private static readonly MapData Map = Shared.Scene.Data;
    private static readonly RegionId Delve = new(10000060), Domain = new(10000043), Pochven = new(10000070);
    private static readonly SystemId Jita = new(30000142), OneDq = new(30004759);
    private static readonly float Spacing = Shared.Scene.Schematic.Spacing;

    public static TheoryData<int> Regions => [.. Map.Regions.Where(region => !region.Hidden).Select(region => region.Id.Value)];

    [Theory]
    [MemberData(nameof(Regions))]
    public void Every_region_keeps_its_places_and_has_its_neighbours_beside_it(int id)
    {
        var region = new RegionId(id);
        var cut = RegionMapBuilder.Of(Map, region, Spacing);

        Assert.Equal(Map.Systems.Where(system => system.Region == region), cut.Systems.Where(system => system.Region == region));
        var beyond = cut.Systems.Where(system => system.Region != region).ToList();
        Assert.Equal(
            Map.Gates.SelectMany(gate => new[] { (From: gate.A, To: gate.B), (From: gate.B, To: gate.A) }).Where(gate => Map[gate.From].Region == region && Map[gate.To].Region != region).Select(gate => gate.To).ToHashSet(),
            beyond.Select(system => system.Id).ToHashSet());
        foreach (var system in beyond)
        {
            Assert.Equal(Map[system.Id], system with { Schematic = Map[system.Id].Schematic });
            Assert.Contains(cut.NeighboursOf(system.Id), inside => inside.Region == region && Apart(inside, system) <= 4.6 * Spacing);

            // Never on top of another system.
            Assert.All(cut.Systems.Where(other => other.Id != system.Id), other => Assert.True(Apart(other, system) > Spacing * 0.6, $"{system.Name} covers {other.Name}"));
        }
    }

    [Fact]
    public void The_same_region_always_looks_the_same() => Assert.Equal(RegionMapBuilder.Of(Map, Delve, Spacing).Systems, RegionMapBuilder.Of(Map, Delve, Spacing).Systems);

    [Fact]
    public void Only_bridges_that_lead_out_bring_their_other_end()
    {
        SystemId inside = Map.Systems.First(system => system.Region == Delve && system.Id != OneDq).Id, amarr = new(30002187);
        var cut = RegionMapBuilder.Of(Map, Delve, Spacing, [(OneDq, Jita), (OneDq, inside), (Jita, amarr)]);

        Assert.True(Apart(cut[OneDq], cut[Jita]) <= 4.6 * Spacing);
        Assert.Null(cut.Find(amarr));
    }

    [Fact]
    public void A_region_without_gates_out_is_alone() => Assert.All(RegionMapBuilder.Of(Map, Pochven, Spacing).Systems, system => Assert.Equal(Pochven, system.Region));

    [Fact]
    public void Systems_beyond_say_where_they_are_and_have_no_labels_or_borders_of_their_own()
    {
        var scene = new MapScene(RegionMapBuilder.Of(Map, Delve, Spacing), Delve);
        var geometry = new MapGeometry(scene, LayoutKind.Schematic, Shared.Text, new MapOptions());
        int beyond = Enumerable.Range(0, scene.Systems.Length).First(scene.IsOutside);

        Assert.False(scene.IsOutside(scene.IndexOf(OneDq)));
        Assert.Equal($"({Map[scene.Systems[beyond].Region].Name.English})", geometry.RegionOf(beyond));
        Assert.True(geometry.Names[beyond].Box.Height > geometry.Names[scene.IndexOf(OneDq)].Box.Height);
        Assert.Empty(geometry.Exits);
        Assert.Equal("Delve", Assert.Single(geometry.RegionNames).Text);
        Assert.All(geometry.ConstellationNames, name => Assert.Equal(Delve, Map[name.Constellation!.Value].Region));
        var inside = Enumerable.Range(0, scene.Systems.Length).Where(i => !scene.IsOutside(i)).Select(i => geometry.ConstellationOf[i]).ToHashSet();
        Assert.All(geometry.Borders, piece => Assert.True(inside.Contains(piece.Own) || inside.Contains(piece.Other)));
    }

    [Fact]
    public void The_largest_region_opens_with_names()
    {
        var navigator = new MapNavigator(new MapGeometrySet(new MapScene(RegionMapBuilder.Of(Map, Domain, Spacing), Domain), Shared.Text, new MapOptions()));
        navigator.Resize(new SKSize(1280, 800));

        Assert.Equal((DetailLevel.Region, null), (navigator.Level, navigator.RegionInView));
    }

    [Fact]
    public void A_region_keeps_still_while_the_character_that_is_followed_can_be_seen()
    {
        var navigator = new MapNavigator(new MapGeometrySet(new MapScene(RegionMapBuilder.Of(Map, Delve, Spacing), Delve), Shared.Text, new MapOptions()));
        navigator.Resize(new SKSize(1280, 800));
        var whole = navigator.Camera;
        navigator.Follow(OneDq);
        Assert.Equal((whole, false), (navigator.Camera, navigator.Moving));

        navigator.ZoomBy(6, new SKPoint(1279, 1));
        navigator.Advance(TimeSpan.Zero);
        navigator.Advance(TimeSpan.FromSeconds(5));
        navigator.Follow(OneDq);
        Assert.True(navigator.Moving);
    }

    private static double Apart(SolarSystem a, SolarSystem b) => Math.Sqrt(Math.Pow(a.Schematic.X - b.Schematic.X, 2) + Math.Pow(a.Schematic.Y - b.Schematic.Y, 2));
}

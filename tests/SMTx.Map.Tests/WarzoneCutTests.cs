using SkiaSharp;
using SMTx.Core.Maps;

namespace SMTx.Map.Tests;

public sealed class WarzoneCutTests
{
    private static readonly MapData Map = Shared.Scene.Data;
    private static readonly SystemId Amamake = new(30002537), Jita = new(30000142);

    public static TheoryData<Warzone, int> Zones => new() { { Warzone.AmarrMinmatar, 70 }, { Warzone.CaldariGallente, 90 } };

    [Theory]
    [MemberData(nameof(Zones))]
    public void Every_system_of_a_warzone_has_its_own_area_around_it(Warzone zone, int count)
    {
        var geometry = Geometry(zone);
        var scene = geometry.Scene;
        int[] inside = [.. Enumerable.Range(0, scene.Systems.Length).Where(i => !scene.IsBeyond(i))];

        Assert.Equal(count, inside.Length);
        Assert.Equal(inside, Enumerable.Range(0, scene.Systems.Length).Where(i => geometry.Areas[i].Length > 0));
        foreach (int system in inside)
        {
            Assert.True(geometry.AreaPieces[system].Count(piece => Holds(piece, geometry.Layout.Points[system])) >= 1, $"{scene.Systems[system].Name} is not in its area");

            // The pieces fill the area: nothing twice and nothing left out, but for corners too small to see.
            double area = Math.Abs(Size(geometry.Areas[system]));
            Assert.InRange(geometry.AreaPieces[system].Sum(piece => Math.Abs(Size(piece))), area * 0.97, area * 1.001);
        }
    }

    [Theory]
    [MemberData(nameof(Zones))]
    public void Neighbours_agree_about_the_side_between_them(Warzone zone, int count)
    {
        var geometry = Geometry(zone);
        int joined = 0;
        for (int system = 0; system < geometry.Areas.Length; system++)
        {
            var area = geometry.Areas[system];
            for (int k = 0; k < area.Length; k++)
            {
                if (area[k].Beyond is >= 0 and var other)
                {
                    joined++;
                    var (from, to, back) = (area[k].Place, area[(k + 1) % area.Length].Place, geometry.Areas[other]);
                    Assert.Contains(Enumerable.Range(0, back.Length), i => back[i].Beyond == system && back[i].Place == to && back[(i + 1) % back.Length].Place == from);
                }
            }
        }

        Assert.True(joined > 3 * count, $"{joined} sides");
    }

    [Fact]
    public void Systems_near_a_warzone_are_there_without_an_area_or_labels()
    {
        var geometry = Geometry(Warzone.AmarrMinmatar);
        var scene = geometry.Scene;
        int beyond = Enumerable.Range(0, scene.Systems.Length).First(scene.IsBeyond);

        Assert.Equal((new MapPart(Warzone: Warzone.AmarrMinmatar), null), (scene.Part, scene.Region));
        Assert.False(scene.IsBeyond(scene.IndexOf(Amamake)));
        Assert.Equal(-1, scene.IndexOf(Jita));
        Assert.Empty(geometry.AreaPieces[beyond]);
        Assert.Empty(geometry.Gaps);
        Assert.Contains(geometry.RegionNames, name => name.Text == "Heimatar");
        var known = scene.Systems.Where((_, i) => !scene.IsBeyond(i)).Select(system => system.Constellation).ToHashSet();
        Assert.All(geometry.ConstellationNames, name => Assert.Contains(name.Constellation!.Value, known));
    }

    [Fact]
    public void Systems_are_the_same_as_on_the_whole_map_but_for_their_place()
    {
        var warzone = Map.Find(Warzone.CaldariGallente)!;
        var cut = WarzoneCut.Of(Map, warzone);

        Assert.Equal(warzone.Places.Length, cut.Systems.Length);
        Assert.All(warzone.Places, place => Assert.Equal(Map[place.System] with { Schematic = place.Place }, cut[place.System]));
    }

    [Fact]
    public void A_warzone_without_a_map_is_refused() =>
        Assert.Throws<ArgumentException>(() => new MapScene(RegionCut.Of(Map, new(10000060), Shared.Scene.Schematic.Spacing), Warzone.AmarrMinmatar));

    private static MapGeometry Geometry(Warzone zone) =>
        new(new MapScene(WarzoneCut.Of(Map, Map.Find(zone)!), zone), LayoutKind.Schematic, Shared.Text, new MapOptions());

    private static double Size(AreaCorner[] corners) => corners.Select((corner, i) =>
    {
        var next = corners[(i + 1) % corners.Length].Place;
        return (((double)corner.Place.X * next.Y) - ((double)next.X * corner.Place.Y)) / 2;
    }).Sum();

    private static bool Holds(AreaCorner[] piece, SKPoint point)
    {
        var sides = piece.Select((corner, i) =>
        {
            var (a, b) = (corner.Place, piece[(i + 1) % piece.Length].Place);
            return ((b.X - a.X) * (point.Y - a.Y)) - ((b.Y - a.Y) * (point.X - a.X));
        }).ToList();
        return sides.All(side => side >= -1e-4) || sides.All(side => side <= 1e-4);
    }
}

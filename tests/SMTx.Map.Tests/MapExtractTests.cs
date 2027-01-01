using SkiaSharp;
using SMTx.Core.Maps;
using SMTx.Core.Routes;

namespace SMTx.Map.Tests;

public sealed class MapExtractTests
{
    private static readonly MapData Map = Shared.Geometries.Scene.Data;
    private static readonly SystemId Jita = new(30000142), Perimeter = new(30000144);
    private static readonly RegionId TheForge = new(10000002);

    [Fact]
    public void A_region_comes_with_what_is_just_beyond_its_gates()
    {
        var part = MapExtract.OfRegion(Map, TheForge);

        Assert.All(Map.Systems.Where(system => system.Region == TheForge), system => Assert.NotNull(part.Find(system.Id)));
        foreach (var beyond in part.Systems.Where(system => system.Region != TheForge))
        {
            Assert.Contains(Map.Gates, gate => (gate.A == beyond.Id && Map[gate.B].Region == TheForge) || (gate.B == beyond.Id && Map[gate.A].Region == TheForge));
        }

        // The systems are where they are on the whole map, with their real names.
        Assert.Equal(Map[Jita], part[Jita]);
    }

    [Fact]
    public void Bridges_that_lead_out_have_their_other_end()
    {
        SystemId amarr = new(30002187), dodixie = new(30002659), rens = new(30002510);
        var part = MapExtract.OfRegion(Map, TheForge, [(amarr, Jita), (dodixie, rens)]);
        Assert.Equal((Map[amarr], null), (part.Find(amarr), part.Find(dodixie)));
    }

    [Fact]
    public void Rows_follow_the_number_of_jumps()
    {
        var jumps = new JumpMap(Map).Within(Jita, 3);
        var part = MapExtract.InRows(Map, jumps, 1);

        Assert.Equal(jumps.Count, part.Systems.Length);
        double top = part[Jita].Schematic.Y;
        foreach (var system in part.Systems)
        {
            // Every other system is a bit lower, but never as low as the next row.
            Assert.InRange(system.Schematic.Y - top, jumps[system.Id] * 100, (jumps[system.Id] * 100) + 50);
        }

        Assert.All(part.Gates, gate => Assert.InRange(Math.Abs(jumps[gate.A] - jumps[gate.B]), 0, 1));
        Assert.Equal(part.Systems.Length, part.Systems.Select(system => system.Schematic).Distinct().Count());
    }

    [Fact]
    public void A_place_without_any_gate_is_a_map_with_one_system()
    {
        var part = MapExtract.InRows(Map, new Dictionary<SystemId, int> { [Jita] = 0 }, 1);
        var navigator = new MapNavigator(new MapGeometrySet(new MapScene(part), new MapText(NameLanguage.English, 1), new MapOptions()));
        navigator.Resize(new SKSize(300, 200));
        navigator.ShowAll(animate: false);

        var place = navigator.Camera.ToView(navigator.Geometry.Layout.Points[0], navigator.View);
        Assert.InRange(place.X, 0, 300);
        Assert.InRange(place.Y, 0, 200);
    }

    [Fact]
    public void An_overlay_leaves_the_background_alone()
    {
        var navigator = new MapNavigator(new MapGeometrySet(new MapScene(MapExtract.Of(Map, new HashSet<SystemId> { Jita, Perimeter })), new MapText(NameLanguage.English, 1), new MapOptions()));
        navigator.Resize(new SKSize(300, 200));
        using var surface = SKSurface.Create(new SKImageInfo(300, 200));
        using var renderer = new MapRenderer();

        surface.Canvas.Clear(SKColors.Magenta);
        renderer.Draw(surface.Canvas, null, navigator.CreateFrame(MapTheme.Dark, 1) with { IsSeeThrough = true }, new SKSize(300, 200));
        Assert.Equal(SKColors.Magenta, Corner());
        renderer.Draw(surface.Canvas, null, navigator.CreateFrame(MapTheme.Dark, 1), new SKSize(300, 200));
        Assert.Equal(MapTheme.Dark.Background, Corner());

        SKColor Corner()
        {
            using var image = surface.Snapshot();
            using var pixels = image.PeekPixels();
            return pixels.GetPixelColor(1, 1);
        }
    }
}

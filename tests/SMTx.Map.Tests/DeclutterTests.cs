using SkiaSharp;
using SMTx.Core.Maps;
using SMTx.Tests.Shared;

namespace SMTx.Map.Tests;

public sealed class DeclutterTests
{
    private static readonly SKRect Box = new(-10, -5, 10, 5);

    [Fact]
    public void Boxes_come_apart_on_the_axis_that_frees_them_first()
    {
        // Side by side, 2 apart: a width of 20 pixels needs a scale of 10. Diagonally, the height is enough at a scale of 5.
        Assert.Equal(10, Declutter.ApartFrom(new(0, 0), Box, new(2, 0), Box));
        Assert.Equal(5, Declutter.ApartFrom(new(0, 0), Box, new(2, 2), Box));
        Assert.Equal(5, Declutter.ApartFrom(new(2, 2), Box, new(0, 0), Box));
        Assert.Equal(float.PositiveInfinity, Declutter.ApartFrom(new(1, 1), Box, new(1, 1), Box));
    }

    [Theory]
    [InlineData(LayoutKind.Schematic)]
    [InlineData(LayoutKind.Geographic)]
    public void No_shown_name_covers_another_name_or_a_system(LayoutKind kind)
    {
        var geometry = Shared.Geometry(kind);
        var points = geometry.Layout.Points.ToArray();
        SKRect Body(int i)
        {
            // Text does not fill the height of its box, so the box may overlap the edge of a pill.
            var pill = geometry.Pills[i].Box;
            pill.Inflate(0, -geometry.NameSlack);
            return geometry.Icons[i].Length == 0 ? pill : pill with { Bottom = geometry.IconBox(geometry.Pills[i].Box, 0, 1).Bottom };
        }

        float start = DetailLevels.StartOf(DetailLevel.Region, geometry.Layout);
        foreach (float scale in new[] { start, start * 1.3f, start * 2, start * 4 })
        {
            int[] shown = [.. Enumerable.Range(0, points.Length).Where(i => geometry.Names[i].IsShownAt(scale))];
            var near = new List<int>();
            foreach (int i in shown)
            {
                var name = At(points[i], geometry.Names[i].Box, scale);
                name.Inflate(-0.1f, -0.1f); // touching is fine
                near.Clear();
                geometry.Layout.Find(new SKRect(points[i].X - (250 / scale), points[i].Y - (60 / scale), points[i].X + (250 / scale), points[i].Y + (60 / scale)), near);
                foreach (int j in near.Where(j => j != i))
                {
                    Assert.False(name.IntersectsWith(At(points[j], Body(j), scale)), $"{Name(i)} covers the system {Name(j)} at {scale}");
                    Assert.False(geometry.Names[j].IsShownAt(scale) && name.IntersectsWith(At(points[j], geometry.Names[j].Box, scale)),
                        $"{Name(i)} covers the name {Name(j)} at {scale}");
                }
            }
        }

        string Name(int i) => geometry.Scene.Systems[i].Name.English;
        static SKRect At(SKPoint place, SKRect box, float scale)
        {
            box.Offset(place.X * scale, place.Y * scale);
            return box;
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void All_systems_change_to_values_and_cards_at_the_same_scale(float textSize)
    {
        var geometry = textSize == 1 ? Shared.Geometry(LayoutKind.Schematic) : new MapGeometry(Shared.Scene, LayoutKind.Schematic, new MapText(NameLanguage.English, textSize), new MapOptions());

        Assert.Equal([geometry.ValuesFrom], geometry.Pills.Select(pill => pill.From).Distinct());
        Assert.Single(geometry.Cards.Select(card => card.From).Distinct());
    }

    [Fact]
    public void Close_pairs_do_not_hold_back_the_others()
    {
        var geometry = Shared.Geometry(LayoutKind.Geographic);

        int late = geometry.Pills.Count(pill => pill.From > geometry.ValuesFrom);
        Assert.InRange(late, 1, geometry.Pills.Length / 4);
        Assert.InRange(geometry.ValuesFrom, DetailLevels.StartOf(DetailLevel.Region, geometry.Layout), DetailLevels.StartOf(DetailLevel.Region, geometry.Layout) * 1.1f);
    }

    // The acceptance test of phase 1: every region that SMT shows is readable in the schematic layout. The map uses the system font, and
    // the limits were measured with the Windows one. Other systems have wider fonts, which affects Domain most: it
    // leaves out up to 16% on macOS and 13% on Ubuntu. See docs/phase-1-results.md.
    [Theory]
    [InlineData(NameLanguage.English, 0.06, 1.6f)]
    [InlineData(NameLanguage.Japanese, 0.08, 2f)] // longer names
    [InlineData(NameLanguage.Korean, 0.08, 1.6f)]
    [InlineData(NameLanguage.Chinese, 0.06, 1.6f)] // the other languages use English names for nearly every system
    public void Every_region_is_readable_when_it_fills_the_window(NameLanguage language, double mostLeftOut, float closer)
    {
        var navigator = new MapNavigator(language == NameLanguage.English
            ? Shared.Geometries
            : new MapGeometrySet(Shared.Scene, new MapText(language, 1), new MapOptions()));
        navigator.Resize(new SKSize(1280, 800));
        double limit = mostLeftOut;
        if (!OperatingSystem.IsWindows())
        {
            (limit, closer) = (0.2, 2);
        }

        var problems = new List<string>();
        foreach (var region in Shared.Scene.Data.Regions.Where(r => !r.Hidden))
        {
            navigator.ShowRegion(region.Id, animate: false);
            float scale = navigator.Camera.Scale;
            int[] systems = [.. Enumerable.Range(0, Shared.Scene.Systems.Length).Where(i => Shared.Scene.Systems[i].Region == region.Id)];
            int Unnamed(float at) => systems.Count(i => !navigator.Geometry.Names[i].IsShownAt(at) && !navigator.Geometry.Cards[i].IsShownAt(at));

            Check(navigator.Level >= DetailLevel.Region, $"{region.Name} opens at {navigator.Level}");
            Check(!systems.Any(i => navigator.Geometry.Dots[i].IsShownAt(scale)), $"{region.Name} has systems without a value");
            Check(Unnamed(scale) <= systems.Length * limit, $"{region.Name} leaves out {Unnamed(scale)} of {systems.Length} names");
            Check(Unnamed(scale * closer) == 0, $"{region.Name} still leaves out {Unnamed(scale * closer)} names one zoom step closer");
        }

        // All problems at once, because the other systems are usually only seen in the build log.
        Assert.True(problems.Count == 0, string.Join('\n', problems));

        void Check(bool good, string problem)
        {
            if (!good)
            {
                problems.Add(problem);
            }
        }
    }
}

internal static class Shared
{
    public static MapScene Scene { get; } = new(ShippedMap.Load());

    public static MapText Text { get; } = new(NameLanguage.English, 1);

    public static MapGeometrySet Geometries { get; } = new(Scene, Text, new MapOptions());

    /// <summary>For checking the background colour, which a letter of a region name could cover.</summary>
    public static MapGeometrySet WithoutRegionNames { get; } = new(Scene, Text, new MapOptions(RegionNames: false));

    public static MapGeometry Geometry(LayoutKind kind) => Geometries[kind];
}

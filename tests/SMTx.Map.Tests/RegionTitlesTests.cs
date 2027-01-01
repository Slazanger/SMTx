using SkiaSharp;
using SMTx.Core;
using SMTx.Core.Maps;

namespace SMTx.Map.Tests;

public sealed class RegionTitlesTests
{
    private static readonly SKSize View = new(640, 480);
    private static readonly RegionId Delve = new(10000060);

    [Theory]
    [InlineData(LayoutKind.Schematic)]
    [InlineData(LayoutKind.Geographic)]
    public void They_take_over_where_the_names_on_the_whole_map_end(LayoutKind layout)
    {
        float end = Shared.Geometry(layout).RegionNames[0].Mark.Until;

        Assert.Equal(0, RegionTitles.StrengthAt(Frame(Shared.Geometries, layout, end * 0.99f)));
        Assert.Equal(1, RegionTitles.StrengthAt(Frame(Shared.Geometries, layout, end * 1.1f)));
    }

    [Theory]
    [InlineData(NameLanguage.English)]
    [InlineData(NameLanguage.Japanese)]
    public void Every_region_has_one_and_none_cover_each_other_in_the_schematic_layout(NameLanguage language)
    {
        var geometry = new MapGeometrySet(Shared.Scene, new MapText(language, 1), new MapOptions()).Schematic;

        var titles = RegionTitles.Find(geometry);

        Assert.Equal(geometry.RegionNames.Select(name => name.Text).Order(), titles.Select(title => title.Text).Order());
        Assert.DoesNotContain(titles, a => titles.Any(b => a != b && a.Box.IntersectsWith(b.Box)));
    }

    [Fact]
    public void A_name_lies_among_the_systems_of_its_region()
    {
        var geometry = Shared.Geometries.Schematic;
        var systems = Enumerable.Range(0, Shared.Scene.Systems.Length).Where(i => Shared.Scene.Systems[i].Region == Delve);
        var region = MapLayout.BoundsOf(systems.Select(i => geometry.Layout.Points[i]));

        var title = RegionTitles.Find(geometry).Single(title => title.Text == "Delve");

        Assert.True(region.Contains(title.Box));
    }

    [Fact]
    public void A_name_moves_with_the_systems_when_the_map_is_moved()
    {
        var (camera, letter) = OnLetter();
        const int Across = 40, Down = -25;
        var moved = new MapCamera(new(camera.Centre.X - (Across / camera.Scale), camera.Centre.Y - (Down / camera.Scale)), camera.Scale);

        using var before = Draw(Shared.Geometries, camera);
        using var after = Draw(Shared.Geometries, moved);

        Assert.NotEqual(MapTheme.Dark.Background, before.GetPixel(letter.X, letter.Y));
        Assert.Equal(before.GetPixel(letter.X, letter.Y), after.GetPixel(letter.X + Across, letter.Y + Down));
    }

    [Fact]
    public void They_can_be_turned_off_and_are_never_over_a_game_or_on_the_map_of_one_region()
    {
        var off = new MapGeometrySet(Shared.Scene, Shared.Text, new MapOptions(RegionNames: false));
        var one = new MapGeometrySet(new MapScene(RegionMapBuilder.Of(Shared.Scene.Data, Delve, Shared.Scene.Schematic.Spacing), Delve), Shared.Text, new MapOptions());
        var (camera, letter) = OnLetter();

        Assert.Equal(1, RegionTitles.StrengthAt(Frame(Shared.Geometries, LayoutKind.Schematic, camera.Scale)));
        Assert.Equal(0, RegionTitles.StrengthAt(Frame(Shared.Geometries, LayoutKind.Schematic, camera.Scale) with { IsSeeThrough = true }));
        Assert.Equal(0, RegionTitles.StrengthAt(Frame(one, LayoutKind.Schematic, 1000)));
        Assert.Equal(0, RegionTitles.StrengthAt(Frame(off, LayoutKind.Schematic, camera.Scale)));
        using var picture = Draw(off, camera);
        Assert.Equal(MapTheme.Dark.Background, picture.GetPixel(letter.X, letter.Y));
    }

    /// <summary>Looks at the vertical stroke of the D in "Delve", zoomed in far enough that no system is on it.</summary>
    private static (MapCamera Camera, SKPointI Letter) OnLetter()
    {
        var geometry = Shared.Geometries.Schematic;
        var box = RegionTitles.Find(geometry).Single(title => title.Text == "Delve").Box;
        var camera = new MapCamera(new(box.Left + (box.Height * 0.15f), box.MidY), 400 / geometry.Layout.Spacing);

        // Finds a pixel that only the name can have coloured, whatever the font.
        using var with = Draw(Shared.Geometries, camera);
        using var without = Draw(new MapGeometrySet(Shared.Scene, Shared.Text, new MapOptions(RegionNames: false)), camera);
        for (int y = 100; y < View.Height - 100; y += 4)
        {
            for (int x = 100; x < View.Width - 100; x += 4)
            {
                if (without.GetPixel(x, y) == MapTheme.Dark.Background && with.GetPixel(x, y) != without.GetPixel(x, y)
                    && with.GetPixel(x - 3, y) == with.GetPixel(x + 3, y) && with.GetPixel(x, y) == with.GetPixel(x + 3, y))
                {
                    return (camera, new(x, y));
                }
            }
        }

        throw new InvalidOperationException("The name is not in the picture.");
    }

    private static SKBitmap Draw(MapGeometrySet geometries, MapCamera camera)
    {
        using var renderer = new MapRenderer();
        var bitmap = new SKBitmap((int)View.Width, (int)View.Height);
        using var canvas = new SKCanvas(bitmap);
        renderer.Draw(canvas, null, new MapFrame(geometries, LayoutKind.Schematic, MapTheme.Dark, camera, 1), View);
        return bitmap;
    }

    private static MapFrame Frame(MapGeometrySet geometries, LayoutKind layout, float scale) => new(geometries, layout, MapTheme.Dark, new(geometries[layout].Layout.Points[0], scale), 1);
}

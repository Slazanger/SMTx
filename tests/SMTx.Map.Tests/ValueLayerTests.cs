using SkiaSharp;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;

namespace SMTx.Map.Tests;

public sealed class ValueLayerTests : IDisposable
{
    private static readonly SystemId Jita = new(30000142), Perimeter = new(30000144);
    private static readonly SKSize View = new(640, 480);
    private static readonly SKColor Colour = new(0xFF336699);
    private readonly MapGeometry _geometry = Shared.Geometry(LayoutKind.Schematic);
    private readonly SpriteAtlas _atlas = SpriteAtlas.Create(Shared.Geometries, MapTheme.Dark, 1);

    public void Dispose() => _atlas.Dispose();

    [Fact]
    public void A_value_colours_and_names_the_systems_it_knows_and_mutes_the_others()
    {
        var mapValues = ValuesOf(new SystemValue(Jita, "1.2k", Colour, "extra"));
        using var own = ValueLayer.AtlasFor(_geometry, MapTheme.Dark, mapValues, 1);
        var (dots, _, texts) = ValueLayer.Items(_geometry, MapTheme.Dark, _atlas, mapValues, own);

        int jita = Shared.Scene.IndexOf(Jita);
        Assert.Equal(Colour, dots[jita].Tint);
        Assert.All(dots.Where((_, i) => i != jita), dot => Assert.Equal(ValueLayer.QuietColour(MapTheme.Dark), dot.Tint));
        Assert.Equal(3, texts.Length); // on the pill, on the card and below the name on the card
    }

    [Fact]
    public void The_ticker_of_an_owner_has_a_colour_of_its_own()
    {
        var mapValues = ValuesOf(new SystemValue(Jita, "", Colour, "EXMPL · 18:20", new TickerMark("EXMPL", StandingLevel.Bad)));
        using var own = ValueLayer.AtlasFor(_geometry, MapTheme.Dark, mapValues, 1);
        var (_, _, texts) = ValueLayer.Items(_geometry, MapTheme.Dark, _atlas, mapValues, own);
        Assert.Equal(2, texts.Length); // the ticker, and the time after it
        Assert.Equal(texts[0].Box.Right - SpriteAtlas.Halo, texts[1].Box.Left + SpriteAtlas.Halo, 0.6);
    }

    [Fact]
    public void Security_needs_no_texts_of_its_own() => Assert.Null(ValueLayer.AtlasFor(_geometry, MapTheme.Dark, MapValues.Security, 1));

    [Fact]
    public void A_value_without_a_text_still_has_its_colour()
    {
        var mapValues = ValuesOf(new SystemValue(Jita, "", Colour));
        using var own = ValueLayer.AtlasFor(_geometry, MapTheme.Dark, mapValues, 1);
        var (dots, _, texts) = ValueLayer.Items(_geometry, MapTheme.Dark, _atlas, mapValues, own);
        Assert.Equal(Colour, dots[Shared.Scene.IndexOf(Jita)].Tint);
        Assert.Empty(texts);
    }

    [Fact]
    public void A_logo_stands_on_the_bar_of_the_card_where_there_is_no_text()
    {
        byte[] logo = PictureOf(SKColors.Lime);
        var mapValues = ValuesOf(new SystemValue(Jita, "", Colour, Logo: logo), new SystemValue(Perimeter, "", Colour, Logo: [1, 2, 3]));
        using var own = ValueLayer.AtlasFor(_geometry, MapTheme.Dark, mapValues, 1);
        var (_, _, texts) = ValueLayer.Items(_geometry, MapTheme.Dark, _atlas, mapValues, own);

        // Data that is not a picture is left out.
        var sprite = Assert.Single(texts);
        var card = _geometry.Cards[Shared.Scene.IndexOf(Jita)];
        Assert.Equal((own!.Logo(logo)!.Value, card.From, card.Until), (sprite.Picture, sprite.From, sprite.Until));
        Assert.True((card.Box with { Right = card.Box.Left + _geometry.CardBar }).Contains(sprite.Box));

        // A number takes priority over a logo.
        var numbers = ValuesOf(new SystemValue(Jita, "5", Colour, Logo: logo));
        using var other = ValueLayer.AtlasFor(_geometry, MapTheme.Dark, numbers, 1);
        Assert.Null(other!.Logo(logo));

        static byte[] PictureOf(SKColor colour)
        {
            using var bitmap = new SKBitmap(64, 64);
            bitmap.Erase(colour);
            using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
            return data.ToArray();
        }
    }

    [Fact]
    public void A_total_stands_behind_the_name_of_its_constellation_and_covers_no_other()
    {
        var totals = Shared.Scene.Data.Constellations.Select(constellation => new ConstellationTotal(constellation.Id, "99.9k")).ToArray();
        var mapValues = MapValues.Security with { Kind = ValueKind.Travel, Totals = [.. totals] };
        using var own = ValueLayer.AtlasFor(_geometry, MapTheme.Dark, mapValues, 1);
        var (_, _, texts) = ValueLayer.Items(_geometry, MapTheme.Dark, _atlas, mapValues, own);
        Assert.Equal(_geometry.ConstellationNames.Length, texts.Length);

        float scale = DetailLevels.StartOf(DetailLevel.WideRegion, _geometry.Layout) * 1.5f;
        var names = _geometry.ConstellationNames.Where(name => name.Mark.IsShownAt(scale)).Select(name => At(name.Place, name.Mark.Box, scale)).ToList();
        Assert.NotEmpty(names);
        foreach (var text in texts.Where(text => scale >= text.From && scale < text.Until))
        {
            var box = At(text.Place, text.Box, scale);
            box.Inflate(-SpriteAtlas.Halo - 1, -SpriteAtlas.Halo - 3);
            Assert.DoesNotContain(names, name => name.IntersectsWith(box));
        }
    }

    [Fact]
    public void Neighbours_with_one_background_join_and_others_do_not()
    {
        var (joined, places) = BackgroundLayer.Items(_geometry, _atlas, Background(Colour, Colour));
        Assert.Single(joined);
        Assert.Equal(6, places.Length); // one for each of three zoom levels
        Assert.Empty(BackgroundLayer.Items(_geometry, _atlas, Background(Colour, SKColors.Red)).Gates);
        Assert.Empty(BackgroundLayer.Items(_geometry, _atlas, MapValues.Security).Places);

        static MapValues Background(SKColor a, SKColor b) => MapValues.Security with { Background = [new(Jita, a), new(Perimeter, b)] };
    }

    [Fact]
    public void The_background_fills_the_area_of_each_system_with_a_line_only_where_the_colour_changes()
    {
        var one = BackgroundLayer.Filled(_geometry, Background(Colour));
        int all = one.Edges.Length;
        Assert.Equal(_geometry.Areas[Shared.Scene.IndexOf(Jita)].Length, all);

        // Any neighbour in the layout will do. It does not matter whether there is a gate.
        var next = Shared.Scene.Systems[_geometry.Areas[Shared.Scene.IndexOf(Jita)].First(corner => corner.Beyond >= 0).Beyond].Id;
        int others = BackgroundLayer.Filled(_geometry, Of((next, Colour))).Edges.Length;
        var (areas, joined) = BackgroundLayer.Filled(_geometry, Of((Jita, Colour), (next, Colour)));
        Assert.Equal(2, areas.Length);
        Assert.Equal(all + others - 2, joined.Length);
        Assert.Equal(joined.Length, BackgroundLayer.Filled(_geometry, Of((Jita, Colour), (next, Colour.WithAlpha(50)))).Edges.Length);
        Assert.Equal(joined.Length + 1, BackgroundLayer.Filled(_geometry, Of((Jita, Colour), (next, SKColors.Red))).Edges.Length);

        static MapValues Background(SKColor colour) => Of((Jita, colour));
        static MapValues Of(params (SystemId System, SKColor Colour)[] marks) => MapValues.Security with { Background = [.. marks.Select(mark => new BackgroundMark(mark.System, mark.Colour))] };
    }

    [Fact]
    public void One_line_goes_around_all_areas_that_are_highlighted()
    {
        int jita = Shared.Scene.IndexOf(Jita);
        var next = Shared.Scene.Systems[_geometry.Areas[jita].First(corner => corner.Beyond >= 0).Beyond].Id;
        Assert.Empty(Around(new(Jita, Colour), new(next, Colour)));

        int one = Around(new(Jita, Colour, true), new(next, Colour)).Length, other = Around(new BackgroundMark(next, Colour, true)).Length;
        Assert.Equal(_geometry.Areas[jita].Length, one);
        Assert.Equal(one + other - 2, Around(new(Jita, Colour, true), new(next, Colour, true)).Length);

        var (_, rims) = BackgroundLayer.Rims(_geometry, MapTheme.Dark, _atlas, MapValues.Security with { Background = [new(Jita, Colour, true), new(Perimeter, Colour)] });
        Assert.All(rims, rim => Assert.Equal(_geometry.Layout.Points[jita], rim.Place));
        Assert.Equal(3, rims.Length);

        Line[] Around(params BackgroundMark[] marks) => BackgroundLayer.Outline(_geometry, MapTheme.Dark, MapValues.Security with { Background = [.. marks] });
    }

    [Theory]
    [InlineData(LayoutKind.Schematic, false, true)]
    [InlineData(LayoutKind.Schematic, true, false)]
    [InlineData(LayoutKind.Geographic, false, false)]
    public void Areas_are_filled_in_the_schematic_layout_but_never_over_a_game(LayoutKind layout, bool seeThrough, bool filled)
    {
        using var renderer = new MapRenderer();
        using var bitmap = new SKBitmap(640, 480);
        using var canvas = new SKCanvas(bitmap);
        var geometry = Shared.Geometry(layout);
        int jita = Shared.Scene.IndexOf(Jita);

        // Halfway to a corner of the area, zoomed in so far that this is well away from the card.
        const float Scale = 1000;
        var place = geometry.Layout.Points[jita];
        var corner = _geometry.Areas[jita][0].Place - _geometry.Layout.Points[jita];
        float scale = Scale / _geometry.Layout.Spacing;
        corner = new(corner.X / 2, corner.Y / 2);
        var camera = new MapCamera(place + corner, scale);
        var frame = new MapFrame(Shared.WithoutRegionNames, layout, MapTheme.Dark, camera, 1) { MapValues = MapValues.Security with { Background = [new(Jita, SKColors.Red)] }, IsSeeThrough = seeThrough };
        renderer.Draw(canvas, null, frame, View);
        Assert.Equal(filled, bitmap.GetPixel(320, 240) == SKColors.Red);
    }

    [Fact]
    public void The_ground_is_stronger_on_dark_backgrounds_and_the_same_on_light_ones()
    {
        var weak = Colour.WithAlpha(55);
        Assert.Equal(weak, MapTheme.Light.SystemBackground(weak));
        foreach (var theme in new[] { MapTheme.Dark, MapTheme.Classic })
        {
            Assert.InRange(theme.SystemBackground(weak).Alpha, 80, 110);
            Assert.Equal(Colour, theme.SystemBackground(weak).WithAlpha(255));
            Assert.Equal(Colour, theme.SystemBackground(Colour));
            Assert.True(theme.SystemBackground(Colour.WithAlpha(25)).Alpha < theme.SystemBackground(weak).Alpha);
        }

        // One renderer for all schemes, so that it has to recreate the background for each.
        using var renderer = new MapRenderer();
        var expected = MapTheme.Mix(MapTheme.Dark.Background, SKColors.Red, MapTheme.Dark.SystemBackground(SKColors.Red.WithAlpha(55)).Alpha / 255f);
        Assert.InRange(RedOf(MapTheme.Light), MapTheme.Light.Background.Red - 1, 255);
        Assert.InRange(RedOf(MapTheme.Dark), expected.Red - 2, expected.Red + 2);

        int RedOf(MapTheme theme)
        {
            using var bitmap = new SKBitmap(640, 480);
            using var canvas = new SKCanvas(bitmap);
            int jita = Shared.Scene.IndexOf(Jita);
            var (place, corner) = (_geometry.Layout.Points[jita], _geometry.Areas[jita][0].Place);
            var camera = new MapCamera(new((place.X + corner.X) / 2, (place.Y + corner.Y) / 2), 1000 / _geometry.Layout.Spacing);
            renderer.Draw(canvas, null, new MapFrame(Shared.WithoutRegionNames, LayoutKind.Schematic, theme, camera, 1) { MapValues = MapValues.Security with { Background = [new(Jita, SKColors.Red.WithAlpha(55))] } }, View);
            return bitmap.GetPixel(320, 240).Red;
        }
    }

    [Fact]
    public void Systems_with_stations_are_square_at_every_level_and_others_round()
    {
        var cards = CardLayer.Items(_geometry, MapTheme.Dark, _atlas);
        var (dots, marks, _) = ValueLayer.Items(_geometry, MapTheme.Dark, _atlas, MapValues.Security, null);
        var pictures = cards.Concat(dots).Concat(marks).ToLookup(sprite => sprite.Place, sprite => sprite.Picture);
        foreach (var (name, squareName) in new[]
        {
            (SpriteAtlas.Shapes.Dot, SpriteAtlas.Shapes.SquareDot), (SpriteAtlas.Shapes.Pill, SpriteAtlas.Shapes.SquarePill),
            (SpriteAtlas.Shapes.Card, SpriteAtlas.Shapes.SquareCard), (SpriteAtlas.Shapes.CardBar, SpriteAtlas.Shapes.SquareCardBar),
        })
        {
            var (round, square) = (_atlas.Shape(name), _atlas.Shape(squareName));
            for (int i = 0; i < Shared.Scene.Systems.Length; i++)
            {
                bool stations = Shared.Scene.Systems[i].NpcStations > 0;
                Assert.Contains(stations ? square : round, pictures[_geometry.Layout.Points[i]]);
                Assert.DoesNotContain(stations ? round : square, pictures[_geometry.Layout.Points[i]]);
            }
        }
    }

    [Theory]
    [InlineData(NameLanguage.English)]
    [InlineData(NameLanguage.Russian)]
    [InlineData(NameLanguage.Japanese)]
    public void Names_stay_inside_the_round_corners_of_a_card(NameLanguage language)
    {
        var text = new MapText(language, 1);
        var geometry = new MapGeometry(Shared.Scene, LayoutKind.Schematic, text, new MapOptions());
        float corner = geometry.CardCorner;
        for (int i = 0; i < Shared.Scene.Systems.Length; i++)
        {
            var system = Shared.Scene.Systems[i];
            var card = geometry.Cards[i].Box;
            var size = text.Measure(system.Name.In(language), TextStyle.SystemName);
            var name = geometry.CardNameBox(i, size);
            Assert.True(name.Width > size.Width * 0.7f, $"{system.Name.In(language)} is too small to read");
            Assert.True(system.NpcStations > 0 || IsInside(name.Right, name.Top + (name.Height / 4)), system.Name.In(language));

            bool IsInside(float x, float y)
            {
                float across = Math.Max(x - (card.Right - corner), 0), up = Math.Max(card.Top + corner - y, 0);
                return MathF.Sqrt((across * across) + (up * up)) <= corner;
            }
        }
    }

    [Fact]
    public void Kills_camps_gangs_and_flags_have_places_that_hostiles_do_not_use()
    {
        for (int i = 0; i < Shared.Scene.Systems.Length; i++)
        {
            foreach (var body in new[] { _geometry.Pills[i].Box, _geometry.Cards[i].Box })
            {
                var hostiles = _geometry.BadgeBox(i, body);
                Assert.False(hostiles.IntersectsWith(_geometry.KillBox(i, body)));
                Assert.False(hostiles.IntersectsWith(_geometry.GangBox(i, body)));
                Assert.False(_geometry.KillBox(i, body).IntersectsWith(_geometry.GangBox(i, body)));
                Assert.False(_geometry.GangBox(i, body).IntersectsWith(_geometry.FlagBox(i, body)));
                Assert.False(hostiles.IntersectsWith(_geometry.FlagBox(i, body)));
                Assert.False(hostiles.IntersectsWith(_geometry.FlagBox(i, body, 2)));
            }
        }
    }

    [Theory]
    [InlineData(LayoutKind.Schematic)]
    [InlineData(LayoutKind.Geographic)]
    public void No_mark_covers_the_name_of_its_own_system(LayoutKind kind)
    {
        var geometry = Shared.Geometry(kind);
        for (int i = 0; i < Shared.Scene.Systems.Length; i++)
        {
            var name = geometry.Names[i].Box;
            var body = geometry.Pills[i].Box;
            name.Inflate(0, -3.5f); // text does not fill the height of its box
            Assert.All(
                new[]
                {
                    geometry.BadgeBox(i, body), geometry.KillBox(i, body), geometry.GangBox(i, body), geometry.GangBox(i, body, signs: 2),
                    geometry.FlagBox(i, body), geometry.FlagBox(i, body, 1), geometry.FlagBox(i, body, 2), geometry.PinBox(i, body), geometry.SignBox(i, body, 0), geometry.SignBox(i, body, 1),
                },
                box => Assert.False(box.IntersectsWith(name), $"{Shared.Scene.Systems[i].Name.English}: {box} covers {name}"));
            var shared = SKRect.Intersect(geometry.GangBox(i, body, signs: 2), geometry.SignBox(i, body, 1));
            Assert.True(Math.Min(shared.Width, shared.Height) < 2, // at most, the corners touch
                $"{Shared.Scene.Systems[i].Name.English}: the gang covers {shared} of a sign");
        }
    }

    [Fact]
    public void A_camp_moves_past_the_name_once_there_is_room_on_its_own_half_of_the_gate()
    {
        int moved = 0;
        foreach (var gate in Shared.Scene.Gates)
        {
            var body = _geometry.Pills[gate.A];
            var towards = _geometry.Layout.Points[gate.B] - _geometry.Layout.Points[gate.A];
            Mark[] boxes = [.. _geometry.CampBoxes(gate.A, body, towards)];
            Assert.Equal((body.From, body.Until), body.From < body.Until ? (boxes[0].From, boxes[^1].Until) : (body.From, body.Until));
            if (boxes.Length == 2)
            {
                moved++;
                Assert.Equal(boxes[0].Until, boxes[1].From);
                Assert.False(boxes[1].Box.IntersectsWith(_geometry.Names[gate.A].Box));
                float away = new SKPoint(boxes[1].Box.MidX, boxes[1].Box.MidY).Length;
                Assert.True(away <= (towards.Length * boxes[1].From / 2) + 0.01f);
            }
        }

        Assert.True(moved > 100);
    }

    [Fact]
    public void Kills_show_at_every_level_and_a_gang_along_its_way()
    {
        var marks = LiveMarks.None with { Kills = [new(Jita, 3)], Camps = [new(Jita, Perimeter)], Gangs = [new([Perimeter, Jita], 7)] };
        var (ways, glows, camps, badges) = KillLayer.Items(_geometry, MapTheme.Dark, _atlas, marks, TravelMarks.None, showCounts: true);
        Assert.Single(ways);
        Assert.Single(glows);
        Assert.Equal(4 + 4, badges.Length); // the count and the size on the pill and the card, with their numbers
        foreach (float scale in new[] { 0.5f, 1, 3, 100 }.Select(times => times * DetailLevels.StartOf(DetailLevel.Region, _geometry.Layout)))
        {
            Assert.Single(camps, camp => scale >= camp.From && scale < camp.Until);
        }

        // Where the systems' value is already the number of kills, the count is not repeated.
        Assert.Equal(4, KillLayer.Items(_geometry, MapTheme.Dark, _atlas, marks, TravelMarks.None, showCounts: false).Badges.Length);
    }

    [Fact]
    public void A_bookmark_shows_once_at_every_zoom()
    {
        var flags = BookmarkLayer.Items(_geometry, MapTheme.Dark, _atlas, LiveMarks.None with { Bookmarks = [new(Jita, Colour), new(new(1), Colour)] });
        Assert.All(flags, flag => Assert.Equal(Colour, flag.Tint));
        Assert.All(new[] { 0.001f, 1, 3, 100 }.Select(times => times * DetailLevels.StartOf(DetailLevel.Region, _geometry.Layout)), scale => Assert.Single(flags, flag => scale >= flag.From && scale < flag.Until));
    }

    [Fact]
    public void A_home_and_a_clone_stand_beside_the_bookmark()
    {
        float scale = DetailLevels.StartOf(DetailLevel.Region, _geometry.Layout) * 3;
        var marks = LiveMarks.None with { Bookmarks = [new(Jita, Colour)], Clones = [new(Jita, false), new(Jita, true), new(Perimeter, false), new(new(1), true)] };
        Sprite[] shown = [.. BookmarkLayer.Items(_geometry, MapTheme.Dark, _atlas, marks).Where(sprite => scale >= sprite.From && scale < sprite.Until)];

        Assert.Equal(
            [SpriteAtlas.Shapes.Flag, SpriteAtlas.Shapes.Home, SpriteAtlas.Shapes.Clone, SpriteAtlas.Shapes.Clone],
            shown.Select(sprite => new[] { SpriteAtlas.Shapes.Flag, SpriteAtlas.Shapes.Home, SpriteAtlas.Shapes.Clone }.Single(shape => _atlas.Shape(shape) == sprite.Picture)));
        Assert.All(shown[1..], sprite => Assert.Equal(MapTheme.Dark.Character, sprite.Tint));
        Assert.True(shown[0].Box.Right <= shown[1].Box.Left && shown[1].Box.Right <= shown[2].Box.Left);
        Assert.Equal(_geometry.FlagBox(Shared.Scene.IndexOf(Perimeter), _geometry.BodyAt(Shared.Scene.IndexOf(Perimeter), scale)), shown[3].Box); // no gap is left where there is no bookmark
    }

    [Fact]
    public void Another_value_rebuilds_only_what_depends_on_it()
    {
        using var renderer = new MapRenderer();
        using var surface = SKSurface.Create(new SKImageInfo(640, 480));
        var navigator = new MapNavigator(Shared.Geometries);
        navigator.Resize(View);
        Draw();
        navigator.MapValues = ValuesOf(new SystemValue(Jita, "5", Colour));
        Draw();
        Assert.Equal([nameof(ValueLayer), nameof(KillLayer)], Remade(2));
        navigator.MapValues = navigator.MapValues with { Background = [new(Jita, Colour)] };
        Draw();
        Assert.Equal([nameof(BackgroundLayer), nameof(ValueLayer), nameof(KillLayer)], Remade(2));
        navigator.Live = navigator.Live with { Kills = [new(Jita, 1)] };
        Draw();
        Assert.Equal([nameof(KillLayer)], Remade(3));

        void Draw() => renderer.Draw(surface.Canvas, null, navigator.CreateFrame(MapTheme.Dark, 1), View);
        IEnumerable<string> Remade(int times) => renderer.Layers.Where(layer => layer.ItemsMade == times).Select(layer => layer.GetType().Name);
    }

    private static MapValues ValuesOf(params SystemValue[] values) => MapValues.Security with { Kind = ValueKind.Ratting, Values = [.. values] };

    private static SKRect At(SKPoint place, SKRect box, float scale)
    {
        box.Offset(place.X * scale, place.Y * scale);
        return box;
    }
}

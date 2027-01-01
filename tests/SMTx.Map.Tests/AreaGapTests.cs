using SkiaSharp;

namespace SMTx.Map.Tests;

public sealed class AreaGapTests
{
    private static readonly SKColor Colour = new(0xFF336699);
    private readonly MapGeometry _geometry = Shared.Geometry(LayoutKind.Schematic);

    [Fact]
    public void Systems_in_a_ring_have_a_gap_between_them()
    {
        var (areas, gaps) = Find(Ring(12));
        var gap = Assert.Single(gaps);
        Assert.Equal(12, gap.Sides.Select(side => side.System).Distinct().Count());

        // Every point in the ring is in exactly one area or one piece of the gap, never in two.
        for (float x = -12.1f; x <= 12; x += 1.37f)
        {
            for (float y = -12.3f; y <= 12; y += 1.37f)
            {
                Assert.Equal(1, areas.Concat(gap.Pieces).Count(area => Contains(area, new(x, y))));
            }
        }
    }

    [Fact]
    public void A_ring_that_is_open_has_no_gap() => Assert.Empty(Find(Ring(12)[..8]).Gaps);

    [Fact]
    public void A_gap_with_a_system_in_it_is_left_alone()
    {
        // The ring is so wide that the area of the system in the middle touches no other.
        var ring = Ring(24);
        Assert.Single(Find(ring).Gaps);
        Assert.Empty(Find([.. ring, new(0, 0)]).Gaps);
    }

    [Fact]
    public void Gaps_of_the_real_map_are_filled_completely_and_cover_no_area()
    {
        Assert.NotEmpty(_geometry.Gaps);
        float tiny = _geometry.Layout.Spacing * _geometry.Layout.Spacing * 0.01f;
        Assert.All(_geometry.Gaps, gap =>
        {
            var around = gap.Sides.SelectMany(side => _geometry.Areas[side.System] is var area ? new[] { area[side.Side], area[(side.Side + 1) % area.Length] } : []).ToArray();
            Assert.InRange(gap.Pieces.Sum(Size), Size(around) - tiny, Size(around) + tiny);
        });
        foreach (var piece in _geometry.Gaps.SelectMany(gap => gap.Pieces).Where(piece => Size(piece) > tiny))
        {
            var middle = new SKPoint(piece.Average(corner => corner.Place.X), piece.Average(corner => corner.Place.Y));
            Assert.DoesNotContain(_geometry.Areas, area => Contains(area, middle));
        }
    }

    [Fact]
    public void A_gap_is_filled_and_has_no_line_when_one_colour_surrounds_it()
    {
        var gap = _geometry.Gaps.First(gap => gap.Sides.Select(side => side.System).Distinct().Count() > 2);
        int[] around = [.. gap.Sides.Select(side => side.System).Distinct()];
        var pieces = gap.Pieces.ToHashSet();

        var (areas, edges) = BackgroundLayer.Filled(_geometry, Background(around, _ => Colour));
        Assert.Equal(gap.Pieces.Length, areas.Count(area => pieces.Contains(area.Corners) && area.Colour == Colour));
        Assert.Empty(LinesIn(edges));
        Assert.Empty(LinesIn(BackgroundLayer.Outline(_geometry, MapTheme.Dark, Background(around, _ => Colour, true))));

        // With another owner on one side, or none, the gap stays blank.
        foreach (var other in new[] { Background(around, i => i == around[0] ? SKColors.Red : Colour), Background(around[1..], _ => Colour) })
        {
            (areas, edges) = BackgroundLayer.Filled(_geometry, other);
            Assert.DoesNotContain(areas, area => pieces.Contains(area.Corners));
            Assert.NotEmpty(LinesIn(edges));
        }

        MapValues Background(int[] systems, Func<int, SKColor> colour, bool outlined = false) =>
            MapValues.Security with { Background = [.. systems.Select(i => new BackgroundMark(Shared.Scene.Systems[i].Id, colour(i), outlined))] };

        IEnumerable<Line> LinesIn(Line[] lines)
        {
            var starts = gap.Sides.Select(side => (_geometry.Areas[side.System][side.Side].Place, _geometry.Areas[side.System][(side.Side + 1) % _geometry.Areas[side.System].Length].Place)).ToHashSet();
            return lines.Where(line => starts.Contains((line.A, line.B)));
        }
    }

    [Fact]
    public void Neighbours_agree_on_the_side_they_share()
    {
        var points = _geometry.Layout.Points.ToArray();
        for (int i = 0; i < points.Length; i++)
        {
            foreach (var corner in _geometry.Areas[i].Where(corner => corner.Beyond >= 0))
            {
                // Both corners of the side are equally far from the two systems.
                Assert.Equal(SKPoint.Distance(corner.Place, points[i]), SKPoint.Distance(corner.Place, points[corner.Beyond]), 0.0005f);
            }
        }
    }

    private static (AreaCorner[][] Areas, AreaGap[] Gaps) Find(SKPoint[] points)
    {
        var layout = new MapLayout(LayoutKind.Schematic, points);
        var areas = SystemAreas.Find(layout);
        return (areas, AreaGaps.Find(layout, areas));
    }

    /// <summary>Points around the centre, about as far apart as on the real map.</summary>
    private static SKPoint[] Ring(int count)
    {
        float radius = 3 / MathF.Sin(MathF.PI / count);
        return [.. Enumerable.Range(0, count).Select(k => MathF.SinCos(k * MathF.Tau / count)).Select(at => new SKPoint(at.Cos * radius, at.Sin * radius))];
    }

    private static float Size(AreaCorner[] area) => Math.Abs(area.Select((corner, k) => (corner.Place, Next: area[(k + 1) % area.Length].Place)).Sum(side => (side.Place.X * side.Next.Y) - (side.Next.X * side.Place.Y))) / 2;

    private static bool Contains(AreaCorner[] area, SKPoint place) => area.Select((corner, k) => (A: corner.Place, B: area[(k + 1) % area.Length].Place))
        .All(side => ((side.B.X - side.A.X) * (place.Y - side.A.Y)) - ((side.B.Y - side.A.Y) * (place.X - side.A.X)) > 0);
}

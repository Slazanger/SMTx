using SMTx.Core.Maps;

namespace SMTx.App.Regions;

/// <summary>The position of a region's box in the overview. X and Y are its top left corner.</summary>
public readonly record struct RegionBox(RegionId Region, double X, double Y);

/// <summary>Places one box per region without overlaps, roughly where the region is on the schematic map.</summary>
public static class RegionsLayout
{
    public const double BoxWidth = 184, BoxHeight = 46, Width = 1600, Height = 1180;
    private const double Gap = 12;

    public static IReadOnlyList<RegionBox> Place(MapData data)
    {
        var regions = data.Regions.Where(r => !r.Hidden).OrderBy(r => r.Id.Value).ToArray();
        var systems = data.Systems.ToLookup(s => s.Region);
        double[] x = [.. regions.Select(r => systems[r.Id].Average(s => s.Schematic.X))];
        double[] y = [.. regions.Select(r => systems[r.Id].Average(s => s.Schematic.Y))];
        Stretch(x, Width - BoxWidth);
        Stretch(y, Height - BoxHeight);

        // Push overlapping boxes apart, along the axis where they overlap least, until none overlap.
        for (int round = 0; round < 2000; round++)
        {
            bool moved = false;
            for (int a = 0; a < x.Length; a++)
            {
                for (int b = a + 1; b < x.Length; b++)
                {
                    double tooNearX = BoxWidth + Gap - Math.Abs(x[a] - x[b]), tooNearY = BoxHeight + Gap - Math.Abs(y[a] - y[b]);
                    if (tooNearX <= 0.01 || tooNearY <= 0.01)
                    {
                        continue;
                    }

                    moved = true;
                    if (tooNearX < tooNearY)
                    {
                        Push(x, a, b, tooNearX, Width - BoxWidth);
                    }
                    else
                    {
                        Push(y, a, b, tooNearY, Height - BoxHeight);
                    }
                }
            }

            if (!moved)
            {
                break;
            }
        }

        return [.. regions.Select((r, i) => new RegionBox(r.Id, x[i], y[i]))];
    }

    /// <summary>Pairs of regions connected by a gate.</summary>
    public static IReadOnlyList<(RegionId A, RegionId B)> Links(MapData data) =>
    [
        .. data.Gates
            .Select(g => (A: data[g.A].Region, B: data[g.B].Region))
            .Where(pair => pair.A != pair.B && !data[pair.A].Hidden && !data[pair.B].Hidden)
            .Select(pair => pair.A.Value < pair.B.Value ? pair : (A: pair.B, B: pair.A))
            .Distinct(),
    ];

    private static void Stretch(double[] values, double size)
    {
        double least = values.Min(), most = values.Max();
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = (values[i] - least) / (most - least) * size;
        }
    }

    private static void Push(double[] values, int a, int b, double distance, double most)
    {
        double step = (values[a] < values[b] ? distance : -distance) / 2;
        values[a] = Math.Clamp(values[a] - step, 0, most);
        values[b] = Math.Clamp(values[b] + step, 0, most);
    }
}

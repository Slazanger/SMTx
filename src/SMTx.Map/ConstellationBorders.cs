using SkiaSharp;

namespace SMTx.Map;

/// <summary>A piece of a constellation's border. <see cref="Other"/> is the constellation beyond it, or -1 for open space.</summary>
public readonly record struct BorderPiece(SKPoint A, SKPoint B, int Own, int Other);

/// <summary>Where two areas of different constellations meet, or an area ends, there is a border (decision 0004).</summary>
public static class ConstellationBorders
{
    /// <param name="areas">From <see cref="SystemAreas"/>.</param>
    /// <param name="constellations">A number for the constellation of each system.</param>
    public static BorderPiece[] Find(AreaCorner[][] areas, int[] constellations)
    {
        var pieces = new List<BorderPiece>();
        for (int i = 0; i < areas.Length; i++)
        {
            var area = areas[i];
            for (int k = 0; k < area.Length; k++)
            {
                int beyond = area[k].Beyond;
                if (beyond < 0 || (constellations[beyond] != constellations[i] && i < beyond))
                {
                    pieces.Add(new BorderPiece(area[k].Place, area[(k + 1) % area.Length].Place, constellations[i], beyond < 0 ? -1 : constellations[beyond]));
                }
            }
        }

        return [.. pieces];
    }
}

using SkiaSharp;

namespace SMTx.Map;

/// <summary>Finds the colour that a logo is known by.</summary>
public static class LogoColours
{
    private const int Parts = 36;

    /// <summary>Darker than this there is no telling one colour from another on the map, and lighter than this they all look white.</summary>
    private const float Darkest = 42, Lightest = 72;

    /// <summary>The same for greys. Dark ones may stay dark, because there is no colour to tell.</summary>
    private const float DarkestGrey = 46, LightestGrey = 80;

    /// <summary>What is darker is the black behind a logo or around its lines, and says nothing about how light the logo looks.</summary>
    private const float Black = 0.2f;

    /// <summary>Less than this is a shade of grey.</summary>
    private const float LeastChroma = 0.14f;

    /// <summary>A logo with less colour than this part of its area is black, white or grey, and what is left are the edges of its lines.</summary>
    private const float LeastShare = 0.08f;

    /// <summary>The colour that most of a logo has. Strong colours count more than pale ones, and what is black or white counts only if there is nothing else.</summary>
    /// <param name="file">An image file.</param>
    /// <returns>Light enough for the map. Null if the file cannot be read or shows nothing.</returns>
    public static SKColor? MainOf(byte[] file)
    {
        using var data = SKData.CreateCopy(file);
        using var codec = SKCodec.Create(data);
        using var picture = codec is null ? null : SKBitmap.Decode(codec);
        return picture is null ? null : MainOf(picture.Pixels);
    }

    public static SKColor? MainOf(ReadOnlySpan<SKColor> pixels)
    {
        Span<float> weights = stackalloc float[Parts];
        weights.Clear();
        int seen = 0, coloured = 0, lit = 0;
        float light = 0;
        foreach (var pixel in pixels)
        {
            if (pixel.Alpha < 128)
            {
                continue;
            }

            seen++;
            float chroma = ChromaOf(pixel);
            float bright = Math.Max(pixel.Red, Math.Max(pixel.Green, pixel.Blue)) / 255f;
            if (bright > Black)
            {
                lit++;
                light += bright;
            }

            if (chroma >= LeastChroma)
            {
                coloured++;
                weights[PartOf(pixel)] += chroma;
            }
        }

        if (seen == 0)
        {
            return null;
        }

        if (coloured < seen * LeastShare)
        {
            return SKColor.FromHsl(0, 0, Math.Clamp(light / Math.Max(lit, 1) * 100, DarkestGrey, LightestGrey));
        }

        // Shades of one colour are often on both sides of a border between two parts.
        int best = 0;
        float most = -1;
        for (int i = 0; i < Parts; i++)
        {
            float sum = weights[i] + (0.7f * (weights[Next(i, 1)] + weights[Next(i, -1)]));
            if (sum > most)
            {
                (best, most) = (i, sum);
            }
        }

        float red = 0, green = 0, blue = 0, all = 0;
        foreach (var pixel in pixels)
        {
            float chroma = ChromaOf(pixel);
            if (pixel.Alpha >= 128 && chroma >= LeastChroma && PartOf(pixel) is var part && (part == best || part == Next(best, 1) || part == Next(best, -1)))
            {
                red += pixel.Red * chroma;
                green += pixel.Green * chroma;
                blue += pixel.Blue * chroma;
                all += chroma;
            }
        }

        new SKColor((byte)(red / all), (byte)(green / all), (byte)(blue / all)).ToHsl(out float hue, out float saturation, out float lightness);
        return SKColor.FromHsl(hue, saturation, Math.Clamp(lightness, Darkest, Lightest));
    }

    private static int Next(int part, int step) => (part + step + Parts) % Parts;

    private static float ChromaOf(SKColor colour) =>
        (Math.Max(colour.Red, Math.Max(colour.Green, colour.Blue)) - Math.Min(colour.Red, Math.Min(colour.Green, colour.Blue))) / 255f;

    private static int PartOf(SKColor colour)
    {
        colour.ToHsl(out float hue, out _, out _);
        return Math.Clamp((int)(hue / 360 * Parts), 0, Parts - 1);
    }
}

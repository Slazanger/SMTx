using SkiaSharp;

namespace SMTx.Map.Tests;

public sealed class LogoColoursTests
{
    private static readonly SKColor Red = new(0xFFD02020), Blue = new(0xFF2060D0), Black = new(0xFF101010), White = new(0xFFF0F0F0), Nothing = new(0x00FF00FF);

    [Fact]
    public void The_colour_with_the_most_of_the_logo_wins() => Assert.InRange(HueOf(Mixed((Red, 20), (Blue, 50), (Black, 30))), 210, 225);

    [Fact]
    public void Black_and_white_count_only_if_there_is_nothing_else()
    {
        Assert.InRange((HueOf(Mixed((Red, 15), (White, 45), (Black, 40))) + 10) % 360, 5, 15);

        var grey = LogoColours.MainOf(Mixed((Red, 2), (White, 58), (Black, 40)))!.Value;
        Assert.Equal((grey.Red, grey.Red), (grey.Green, grey.Blue));
    }

    [Fact]
    public void A_dark_grey_logo_is_darker_than_a_white_one_whatever_black_is_around_them()
    {
        var dark = LogoColours.MainOf(Mixed((new(0xFF606060), 50), (Black, 50)))!.Value;
        var light = LogoColours.MainOf(Mixed((White, 50), (Black, 50)))!.Value;
        Assert.InRange(dark.Red, 100, 130);
        Assert.InRange(light.Red, 190, 215);
    }

    [Fact]
    public void What_cannot_be_seen_does_not_count()
    {
        Assert.InRange(HueOf(Mixed((Nothing, 90), (Blue, 10))), 210, 225);
        Assert.Null(LogoColours.MainOf(Mixed((Nothing, 100))));
    }

    [Fact]
    public void Dark_logos_can_be_seen_on_the_map()
    {
        LogoColours.MainOf(Mixed((new(0xFF000040), 100)))!.Value.ToHsl(out float hue, out _, out float lightness);
        Assert.InRange(hue, 235, 245);
        Assert.InRange(lightness, 40, 75);
    }

    [Fact]
    public void An_image_file_is_read_and_anything_else_is_not()
    {
        using var picture = new SKBitmap(8, 8);
        picture.Erase(Blue);
        using var file = picture.Encode(SKEncodedImageFormat.Png, 100);
        Assert.InRange(LogoColours.MainOf(file.ToArray()) is { } colour ? HueOf(colour) : -1, 210, 225);
        Assert.Null(LogoColours.MainOf("not a picture"u8.ToArray()));
        Assert.Null(LogoColours.MainOf(Array.Empty<byte>()));
    }

    private static SKColor[] Mixed(params (SKColor Colour, int Count)[] parts) => [.. parts.SelectMany(part => Enumerable.Repeat(part.Colour, part.Count))];

    private static float HueOf(SKColor[] pixels) => HueOf(LogoColours.MainOf(pixels)!.Value);

    private static float HueOf(SKColor colour)
    {
        colour.ToHsl(out float hue, out _, out _);
        return hue;
    }
}

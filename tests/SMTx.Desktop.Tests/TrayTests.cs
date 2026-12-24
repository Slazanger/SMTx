using SkiaSharp;
using SMTx.App;

namespace SMTx.Desktop.Tests;

public sealed class TrayTests
{
    [Fact]
    public void The_picture_has_a_disc_with_the_symbol_on_it()
    {
        using var picture = SKBitmap.Decode(AppPicture.Draw(64));

        Assert.Equal((64, 64), (picture.Width, picture.Height));
        Assert.Equal(0, picture.GetPixel(0, 0).Alpha);
        Assert.True(picture.Pixels.Count(pixel => pixel.Blue > 200) > 200, "the symbol is missing");
    }

    [Fact]
    public void Without_a_tray_there_is_no_picture() => Assert.Null(new Tray(() => false).Show("Show", "Quit", () => { }, () => { }));

    [Fact]
    public void Linux_answers_whether_there_is_a_tray()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux.");
        Assert.Equal(LinuxTray.IsThere(), LinuxTray.Find() is not null);
    }
}

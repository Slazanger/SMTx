using System.Collections.Concurrent;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using SkiaSharp;

namespace SMTx.App.Events;

/// <summary>The icons that ships and structures have in the game's overview.</summary>
public static class OverviewIcons
{
    /// <summary>The name of the icon to show in place of the one for the kind of event. See <see cref="Core.Ships.Ship.Icon"/>.</summary>
    public static readonly AttachedProperty<string?> NameProperty = AvaloniaProperty.RegisterAttached<PathIcon, string?>("Name", typeof(OverviewIcons));

    /// <summary>What <see cref="NameProperty"/> looks like in the theme in use. The style in Theme/Controls.axaml draws it.</summary>
    public static readonly AttachedProperty<IImage?> PictureProperty = AvaloniaProperty.RegisterAttached<PathIcon, IImage?>("Picture", typeof(OverviewIcons));

    private static readonly ConcurrentDictionary<(string Name, bool IsLight), Bitmap?> Pictures = new();

    static OverviewIcons()
    {
        NameProperty.Changed.AddClassHandler<PathIcon>((icon, _) => Show(icon));
        ThemeVariantScope.ActualThemeVariantProperty.Changed.AddClassHandler<PathIcon>((icon, _) =>
        {
            if (icon.IsSet(NameProperty))
            {
                Show(icon);
            }
        });
    }

    public static string? GetName(PathIcon icon) => icon.GetValue(NameProperty);

    public static void SetName(PathIcon icon, string? name) => icon.SetValue(NameProperty, name);

    public static IImage? GetPicture(PathIcon icon) => icon.GetValue(PictureProperty);

    public static void SetPicture(PathIcon icon, IImage? picture) => icon.SetValue(PictureProperty, picture);

    /// <summary>Null if the app has no icon with that name.</summary>
    public static Bitmap? Find(string name, bool isLight) => Pictures.GetOrAdd((name, isLight), key => Load(key.Name, key.IsLight));

    private static void Show(PathIcon icon)
    {
        var picture = GetName(icon) is { } name ? Find(name, icon.ActualThemeVariant == ThemeVariant.Light) : null;
        SetPicture(icon, picture);
        icon.Classes.Set("overview", picture is not null);
    }

    /// <summary>EVE's icons are white with a black shadow, for its dark windows. On a light theme they are the other way round.</summary>
    private static Bitmap? Load(string name, bool isLight)
    {
        var address = new Uri($"avares://SMTx.App/Assets/Overview/{name}.png");
        if (!AssetLoader.Exists(address))
        {
            return null;
        }

        using var file = AssetLoader.Open(address);
        if (!isLight)
        {
            return new Bitmap(file);
        }

        using var picture = SKBitmap.Decode(file);
        picture.Pixels = [.. picture.Pixels.Select(pixel => new SKColor((byte)(255 - pixel.Red), (byte)(255 - pixel.Green), (byte)(255 - pixel.Blue), pixel.Alpha))];
        using var bytes = picture.Encode(SKEncodedImageFormat.Png, 100);
        return new Bitmap(bytes.AsStream());
    }
}

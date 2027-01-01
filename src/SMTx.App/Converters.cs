using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using SkiaSharp;

namespace SMTx.App;

/// <summary>Converts the map's colours and icons to Avalonia's drawing types.</summary>
public static class Converters
{
    private static readonly ConcurrentDictionary<string, Geometry> Shapes = new();

    /// <summary>The same file is shown repeatedly, in several places. A picture is released along with its file.</summary>
    private static readonly ConditionalWeakTable<byte[], Bitmap> Pictures = [];

    public static IValueConverter Brush { get; } = new FuncValueConverter<SKColor, IBrush>(colour =>
        new ImmutableSolidColorBrush(Color.FromArgb(colour.Alpha, colour.Red, colour.Green, colour.Blue)));

    /// <summary>The same colour, but light enough for text on it to stay easy to read.</summary>
    public static IValueConverter Tint { get; } = new FuncValueConverter<SKColor, IBrush>(colour =>
        new ImmutableSolidColorBrush(Color.FromArgb((byte)(colour.Alpha * 0.12), colour.Red, colour.Green, colour.Blue)));

    /// <summary>An image file, such as a portrait.</summary>
    public static IValueConverter Image { get; } = new FuncValueConverter<byte[]?, IImage?>(file =>
    {
        try
        {
            return file is null ? null : Pictures.GetValue(file, bytes => new Bitmap(new MemoryStream(bytes)));
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException)
        {
            System.Diagnostics.Trace.TraceWarning($"A picture cannot be read: {error.Message}");
            return null;
        }
    });

    public static IValueConverter Icon { get; } = new FuncValueConverter<string?, Geometry?>(path =>
        path is null ? null : Shape(path));

    public static Geometry Shape(string path) => Shapes.GetOrAdd(path, Geometry.Parse);
}

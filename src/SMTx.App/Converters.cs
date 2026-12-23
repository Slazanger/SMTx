using System.Collections.Concurrent;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using SkiaSharp;

namespace SMTx.App;

/// <summary>Turns the map's colours and icons into what Avalonia draws with.</summary>
public static class Converters
{
    private static readonly ConcurrentDictionary<string, Geometry> Shapes = new();

    public static IValueConverter Brush { get; } = new FuncValueConverter<SKColor, IBrush>(colour =>
        new ImmutableSolidColorBrush(Color.FromArgb(colour.Alpha, colour.Red, colour.Green, colour.Blue)));

    public static IValueConverter Icon { get; } = new FuncValueConverter<string?, Geometry?>(path =>
        path is null ? null : Shapes.GetOrAdd(path, Geometry.Parse));
}

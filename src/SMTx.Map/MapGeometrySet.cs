namespace SMTx.Map;

/// <summary>Both layouts, worked out for one text size, language and set of options. Takes a moment to make, so make it off the UI thread.</summary>
public sealed class MapGeometrySet
{
    public MapGeometrySet(MapScene scene, MapText text, MapOptions options)
    {
        (Scene, Text, Options) = (scene, text, options);
        MapGeometry? schematic = null, geographic = null;
        Parallel.Invoke(
            () => schematic = new MapGeometry(scene, LayoutKind.Schematic, text, options),
            () => geographic = new MapGeometry(scene, LayoutKind.Geographic, text, options));
        (Schematic, Geographic) = (schematic!, geographic!);
    }

    public MapScene Scene { get; }

    public MapText Text { get; }

    public MapOptions Options { get; }

    public MapGeometry Schematic { get; }

    public MapGeometry Geographic { get; }

    public MapGeometry this[LayoutKind kind] => kind == LayoutKind.Schematic ? Schematic : Geographic;
}

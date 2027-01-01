namespace SMTx.Map;

/// <summary>Both layouts, calculated for one text size, language and set of options. Takes a moment to create, so do it off the UI thread.</summary>
public sealed class MapGeometrySet
{
    public MapGeometrySet(MapScene scene, MapText text, MapOptions options)
    {
        (Scene, Text, Options) = (scene, text, options);
        MapGeometry? schematic = null, geographic = null;
        Action[] both =
        [
            () => schematic = new MapGeometry(scene, LayoutKind.Schematic, text, options),
            () => geographic = new MapGeometry(scene, LayoutKind.Geographic, text, options),
        ];

        // A browser has only one thread, and waiting for another one is an error there.
        if (Environment.ProcessorCount == 1)
        {
            Array.ForEach(both, make => make());
        }
        else
        {
            Parallel.Invoke(both);
        }

        (Schematic, Geographic) = (schematic!, geographic!);
    }

    public MapScene Scene { get; }

    public MapText Text { get; }

    public MapOptions Options { get; }

    public MapGeometry Schematic { get; }

    public MapGeometry Geographic { get; }

    public MapGeometry this[LayoutKind kind] => kind == LayoutKind.Schematic ? Schematic : Geographic;
}

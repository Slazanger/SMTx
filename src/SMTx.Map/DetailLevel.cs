namespace SMTx.Map;

/// <summary>How much is shown, depending on the zoom (decision 0004).</summary>
public enum DetailLevel
{
    /// <summary>Region names, with systems as dots.</summary>
    Universe,

    /// <summary>Constellation names.</summary>
    WideRegion,

    /// <summary>System names, each with one value.</summary>
    Region,

    /// <summary>A small card for each system.</summary>
    Close,
}

public static class DetailLevels
{
    // In pixels between neighbouring systems.
    private const float WideRegion = 12, Region = 28, Close = 135;

    public static DetailLevel At(MapLayout layout, float scale) =>
        scale >= StartOf(DetailLevel.Close, layout) ? DetailLevel.Close
        : scale >= StartOf(DetailLevel.Region, layout) ? DetailLevel.Region
        : scale >= StartOf(DetailLevel.WideRegion, layout) ? DetailLevel.WideRegion
        : DetailLevel.Universe;

    /// <summary>The scale at which a level begins.</summary>
    public static float StartOf(DetailLevel level, MapLayout layout) => level switch
    {
        DetailLevel.Close => Close,
        DetailLevel.Region => Region,
        DetailLevel.WideRegion => WideRegion,
        _ => 0,
    } / layout.Spacing;
}

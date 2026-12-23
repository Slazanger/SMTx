namespace SMTx.Map;

/// <summary>The outline of each marker as SVG path data in a box of 24 by 24, so that menus can show the same pictures as the map.</summary>
public static class MarkerShapes
{
    public static string PathOf(MarkerIcon icon) => icon switch
    {
        // A star.
        MarkerIcon.MarketHub => "M12 1 L15.1 8.6 L23.3 9.3 L17 14.6 L19 22.6 L12 18.3 L5 22.6 L7 14.6 L0.7 9.3 L8.9 8.6 Z",

        // A flag.
        MarkerIcon.PointOfInterest => "M4 1 H7 V3 H21 L17 8.5 L21 14 H7 V23 H4 Z",

        // A ring.
        MarkerIcon.JoveGate => "M12 1 A11 11 0 1 1 11.99 1 Z M12 6.5 A5.5 5.5 0 1 0 12.01 6.5 Z",

        // A triangle.
        MarkerIcon.Triglavian => "M12 1.5 L23.5 22 H0.5 Z",

        // A shield.
        MarkerIcon.Edencom => "M12 1 L22 4.5 V12 C22 17.5 17.5 21.5 12 23.5 C6.5 21.5 2 17.5 2 12 V4.5 Z",

        // A diamond.
        MarkerIcon.JoveObservatory => "M12 0.5 L22 12 L12 23.5 L2 12 Z",

        // A snowflake.
        _ => "M10.5 1 H13.5 V9.4 L20.8 5.2 L22.3 7.8 L15 12 L22.3 16.2 L20.8 18.8 L13.5 14.6 V23 H10.5 V14.6 L3.2 18.8 L1.7 16.2 L9 12 L1.7 7.8 L3.2 5.2 L10.5 9.4 Z",
    };
}

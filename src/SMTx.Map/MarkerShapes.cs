namespace SMTx.Map;

/// <summary>The outline of each marker as SVG path data in a 24 by 24 box, so that menus can show the same pictures as the map.</summary>
public static class MarkerShapes
{
    /// <summary>A ribbon with a notch, for systems that the player has bookmarked.</summary>
    public const string Bookmark = "M4 1 H20 V23 L12 16.5 L4 23 Z";

    /// <summary>A house, for a home station.</summary>
    public const string Home = "M12 1 L23.5 12 H20 V23 H14.5 V15 H9.5 V23 H4 V12 H0.5 Z";

    /// <summary>Head and shoulders, for a jump clone.</summary>
    public const string Clone = "M12 0.5 A6 6 0 1 1 11.99 0.5 Z M1.5 23.5 C1.5 17 6 14 12 14 C18 14 22.5 17 22.5 23.5 Z";

    /// <summary>A pin that points down, with room for a number.</summary>
    public const string Pin = "M2 0.5 H22 V16.5 H16 L12 23.5 L8 16.5 H2 Z";

    public static string PathOf(GatewayKind kind) => kind switch
    {
        // A spiral with two arms, a ring with a dot, and a four-pointed star.
        GatewayKind.Thera => "M12 1 C19 1 23 6 23 12 C23 15 21 18 18 18 C19 11 17 8 12 7 C9 7 7 9 7 12 C7 15 9 17 12 17 C13 17 14 16.5 15 16 C16 21 13 23 12 23 C5 23 1 18 1 12 C1 6 5 1 12 1 Z",
        GatewayKind.Turnur => "M12 1 A11 11 0 1 1 11.99 1 Z M12 5 A7 7 0 1 0 12.01 5 Z M12 9 A3 3 0 1 1 11.99 9 Z",
        _ => "M12 0.5 L15 9 L23.5 12 L15 15 L12 23.5 L9 15 L0.5 12 L9 9 Z",
    };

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

        // A sun.
        MarkerIcon.BlueStar => "M12 6 A6 6 0 1 1 11.99 6 Z"
            + " M20.2 10.7 L23.6 10.7 L23.6 13.3 L20.2 13.3 Z M18.7 16.9 L21.1 19.3 L19.3 21.1 L16.9 18.7 Z M13.3 20.2 L13.3 23.6 L10.7 23.6 L10.7 20.2 Z M7.1 18.7 L4.7 21.1 L2.9 19.3 L5.3 16.9 Z M3.8 13.3 L0.4 13.3 L0.4 10.7 L3.8 10.7 Z M5.3 7.1 L2.9 4.7 L4.7 2.9 L7.1 5.3 Z M10.7 3.8 L10.7 0.4 L13.3 0.4 L13.3 3.8 Z M16.9 5.3 L19.3 2.9 L21.1 4.7 L18.7 7.1 Z",

        // A snowflake.
        _ => "M10.5 1 H13.5 V9.4 L20.8 5.2 L22.3 7.8 L15 12 L22.3 16.2 L20.8 18.8 L13.5 14.6 V23 H10.5 V14.6 L3.2 18.8 L1.7 16.2 L9 12 L1.7 7.8 L3.2 5.2 L10.5 9.4 Z",
    };
}

using SkiaSharp;
using SMTx.Core.Maps;

namespace SMTx.Map;

/// <summary>The colours of the map. Players can change every one of them, so each needs a name in the options.</summary>
public sealed record MapTheme
{
    public static MapTheme Dark { get; } = new();

    /// <summary>Close to SMT's default colours. Gates and names are lighter, because SMT's are hard to see on this background.</summary>
    public static MapTheme Classic { get; } = new()
    {
        Background = new(0xFF2B2B30),
        SystemName = new(0xFFFFEBCD),
        ConstellationName = new(0xFFB5AFA4),
        Gate = new(0xFFA195E6),
        ConstellationGate = new(0xFF9DB0C4),
        RegionGate = new(0xFFCC7070),
        ConstellationBorder = new(0xFF6B6262),
        ConstellationHighlight = new(0xFFC9B0B0),
        CardFill = new(0xFF37373D),
        CardOutline = new(0xFF708090),
        ExitText = new(0xFFE0A8A0),
    };

    public static MapTheme Light { get; } = new()
    {
        Background = new(0xFFEBEDF0),
        SystemName = new(0xFF1B232D),
        ConstellationName = new(0xFF4A5C73),
        RegionName = new(0xFF10161D),
        Gate = new(0xFF8595A8),
        ConstellationGate = new(0xFF8E78B0),
        RegionGate = new(0xFFB08250),
        ConstellationBorder = new(0xFFC3CBD5),
        ConstellationHighlight = new(0xFF3B6EA8),
        CardFill = new(0xFFFFFFFF),
        CardOutline = new(0xFF9AA8B8),
        ExitText = new(0xFF7A5220),
        Hostile = new(0xFFD0202C),
        Clear = new(0xFF2E9E4F),
        Character = new(0xFF00708A),
        Fleet = new(0xFF6A3FB0),
        DangerZone = new(0xFFE08A00),
        Kill = new(0xFF8A2BE2),
        Route = new(0xFF1F6FEB),
        Bridge = new(0xFF00857A),
        Wormhole = new(0xFFB0268C),
        Reach = new(0xFF3F7D20),
        Selection = new(0xFF10161D),
        Hover = new(0xFF5C6B7C),
    };

    // As if the background of a system were painted this many times.
    private const float DarkBackgroundRepeats = 1.8f;

    public SKColor Background { get; init; } = new(0xFF14181E);

    private bool IsDark => TextOn(Background) == SKColors.White;

    public SKColor SystemName { get; init; } = new(0xFFDDE3EA);

    public SKColor ConstellationName { get; init; } = new(0xFF9FB4CC);

    public SKColor RegionName { get; init; } = new(0xFFF2F5F8);

    public SKColor Gate { get; init; } = new(0xFF93A7C0);

    public SKColor ConstellationGate { get; init; } = new(0xFFB3A3D6);

    public SKColor RegionGate { get; init; } = new(0xFFC79C66);

    public SKColor ConstellationBorder { get; init; } = new(0xFF323D4C);

    public SKColor ConstellationHighlight { get; init; } = new(0xFF8FB6E0);

    public SKColor CardFill { get; init; } = new(0xFF1A2029);

    public SKColor CardOutline { get; init; } = new(0xFF46546A);

    public SKColor ExitText { get; init; } = new(0xFFD9B27C);

    public SKColor Selection { get; init; } = new(0xFFFFFFFF);

    public SKColor Hover { get; init; } = new(0xFF9AA7B8);

    /// <summary>Reports of hostiles.</summary>
    public SKColor Hostile { get; init; } = new(0xFFFF3B3B);

    /// <summary>Reports that nobody is there.</summary>
    public SKColor Clear { get; init; } = new(0xFF4CC76A);

    /// <summary>The player's own characters.</summary>
    public SKColor Character { get; init; } = new(0xFF3FE3F0);

    public SKColor Fleet { get; init; } = new(0xFFC9A6FF);

    public SKColor DangerZone { get; init; } = new(0xFFFFA62B);

    /// <summary>Destroyed ships, gatecamps and gangs.</summary>
    public SKColor Kill { get; init; } = new(0xFFBE7CFF);

    /// <summary>The route and its stops.</summary>
    public SKColor Route { get; init; } = new(0xFFF7F06D);

    /// <summary>Jump bridges.</summary>
    public SKColor Bridge { get; init; } = new(0xFF3CC8B4);

    /// <summary>Wormholes to Thera and Turnur.</summary>
    public SKColor Wormhole { get; init; } = new(0xFFFF8AD8);

    /// <summary>Systems within jump range, and beacons to jump to.</summary>
    public SKColor Reach { get; init; } = new(0xFFA6E36E);

    /// <summary>How strongly system bodies stand out against the background, up to 1. Not a colour in a scheme.</summary>
    public float NodeBrightness { get; init; } = 1;

    /// <summary>The colour of a system body that represents a value. The value and the meaning of its colour stay the same.</summary>
    public SKColor Body(SKColor colour) => NodeBrightness >= 1 ? colour : Mix(Background, colour, NodeBrightness).WithAlpha(colour.Alpha);

    /// <summary>The colour of the background under a system. A dark map swallows much of a translucent colour, so the colour is stronger there.</summary>
    public SKColor SystemBackground(SKColor colour) => IsDark ? colour.WithAlpha((byte)MathF.Round(255 * (1 - MathF.Pow(1 - (colour.Alpha / 255f), DarkBackgroundRepeats)))) : colour;

    /// <summary>The same colours with fainter systems and gates. Routes, bridges and whatever the player points at are unchanged.</summary>
    public MapTheme WithBrightness(float nodes, float connections) => connections >= 1 && nodes >= 1 ? this : this with
    {
        NodeBrightness = nodes,
        Gate = Mix(Background, Gate, connections),
        ConstellationGate = Mix(Background, ConstellationGate, connections),
        RegionGate = Mix(Background, RegionGate, connections),
    };

    // From -1.0 and 0.0 up to 1.0, in the colours that SMT uses.
    private static readonly SKColor[] Security =
    [
        new(0xFF8D3264), new(0xFF722020), new(0xFFBC1117), new(0xFFCE440F), new(0xFFDC6D07), new(0xFFF3FD82),
        new(0xFF71E554), new(0xFF60D9A3), new(0xFF4ECEF8), new(0xFF3A9AEB), new(0xFF2C74E0),
    ];

    /// <summary>The colour of a security status. Not part of a scheme: pilots know these colours by heart.</summary>
    public static SKColor Of(SecurityStatus security, MapOptions options)
    {
        if (security.Class == SecurityClass.Null)
        {
            return options.TrueSecurity && !options.SimpleSecurity && security.Exact < 0 ? Mix(Security[0], new(0xFF1C0A14), (float)Math.Min(-security.Exact, 1)) : Security[0];
        }

        return options.SimpleSecurity
            ? Security[security.Class == SecurityClass.High ? 10 : 4]
            : Security[(int)Math.Clamp(Math.Round(security.Rounded * 10), 1, 10)];
    }

    /// <summary>Black or white, whichever is easier to read on the given colour.</summary>
    public static SKColor TextOn(SKColor colour) =>
        (0.299 * colour.Red) + (0.587 * colour.Green) + (0.114 * colour.Blue) > 140 ? new(0xFF0B0D10) : SKColors.White;

    public static SKColor Of(MarkerIcon icon) => icon switch
    {
        MarkerIcon.MarketHub => new(0xFFFFD24A),
        MarkerIcon.PointOfInterest => new(0xFFF2F2F2),
        MarkerIcon.JoveGate => new(0xFFC79BFF),
        MarkerIcon.Triglavian => new(0xFFFF5A4A),
        MarkerIcon.Edencom => new(0xFF6FA8FF),
        MarkerIcon.JoveObservatory => new(0xFF4FE0C0),
        MarkerIcon.BlueStar => new(0xFF58B8FF),
        _ => new(0xFFBDEBFF),
    };

    public static SKColor Mix(SKColor a, SKColor b, float part) => new(
        (byte)(a.Red + ((b.Red - a.Red) * part)), (byte)(a.Green + ((b.Green - a.Green) * part)), (byte)(a.Blue + ((b.Blue - a.Blue) * part)));
}

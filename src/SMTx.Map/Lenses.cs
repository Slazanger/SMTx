using System.Collections.Immutable;
using SkiaSharp;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Core.Universe;

namespace SMTx.Map;

/// <summary>What the value on each system is about (decision 0004). Saved with each map, so never rename one.</summary>
public enum LensKind
{
    Security,

    /// <summary>Kills of the last while.</summary>
    Intel,

    /// <summary>Killed computer players.</summary>
    Ratting,

    /// <summary>The activity defence multiplier.</summary>
    Sovereignty,

    /// <summary>Jumps.</summary>
    Travel,

    /// <summary>Faction warfare: how far the attackers are.</summary>
    War,

    /// <summary>How corrupted a system is.</summary>
    Insurgency,

    /// <summary>How many jumps away a system is. Only for overlays, which always have somebody to count from.</summary>
    Distance,

    /// <summary>How many upgrades of a sovereignty hub are online.</summary>
    Upgrades,

    /// <summary>What the active character thinks of the owner.</summary>
    Standings,

    /// <summary>Who holds a system, in the colour of that owner.</summary>
    Owner,
}

/// <summary>What the ground under the systems says. One at a time, and muted. Saved with each map, so never rename one.</summary>
public enum GroundKind
{
    None,
    Owner,
    Standings,

    /// <summary>Hubs that can be attacked now or soon, and fights over them.</summary>
    Timers,
    Incursions,

    /// <summary>More or fewer killed computer players than an hour ago.</summary>
    NpcChange,

    /// <summary>Who holds a system in faction warfare, stronger at the front.</summary>
    Occupier,

    /// <summary>Metaliminal storms, stronger near their center.</summary>
    Storms,
}

/// <summary>The ticker of an alliance, with the standing that gives it its colour.</summary>
public readonly record struct TickerMark(string Text, StandingLevel Level);

/// <param name="Text">Short enough for a pill: four characters. Empty for only a colour.</param>
/// <param name="Extra">One more value, shown on the card. Null for the name of the constellation.</param>
/// <param name="Ticker">What <paramref name="Extra"/> starts with, if it has a colour of its own.</param>
/// <param name="Logo">An image file, shown on the card where the text would be. Only for values without a text. The same picture has to be the same object.</param>
public readonly record struct LensValue(SystemId System, string Text, SKColor Colour, string? Extra = null, TickerMark? Ticker = null, byte[]? Logo = null);

/// <param name="Colour">With its strength in the alpha.</param>
/// <param name="IsOutlined">A bright line goes around all of these together.</param>
public readonly record struct GroundMark(SystemId System, SKColor Colour, bool IsOutlined = false);

/// <param name="Level">The standing towards the alliance that the text names. Neutral for anything else.</param>
public readonly record struct ConstellationTotal(ConstellationId Constellation, string Text, StandingLevel Level = StandingLevel.Neutral);

/// <summary>
/// What one map shows about its systems instead of their security. Never changes once made. Systems without a value are muted, because zero and normal are left out.
/// </summary>
public sealed record LensView(LensKind Kind, ImmutableArray<LensValue> Values, ImmutableArray<ConstellationTotal> Totals, ImmutableArray<GroundMark> Ground)
{
    public static LensView Security { get; } = new(LensKind.Security, [], [], []);
}

/// <summary>
/// The colours of lens values. Like those of security they are not part of a scheme. The number is there as well, so no colour has to be told from another. Only standings and owners go without.
/// </summary>
public static class LensColours
{
    public static readonly SKColor Soon = new(0xFFFFA62B), Now = new(0xFFFF4B4B), Campaign = new(0xFFE04BD8), Incursion = new(0xFFE0B040), More = new(0xFF3E9BFF), Fewer = new(0xFFFF8A3D);

    /// <param name="level">From 0 to 1.</param>
    public static SKColor Of(LensKind kind, double level)
    {
        float part = (float)Math.Clamp(level, 0, 1);
        return kind switch
        {
            LensKind.Intel => MapTheme.Mix(new(0xFFE8C547), new(0xFFE03131), part),
            LensKind.Ratting => MapTheme.Mix(new(0xFF2B6B57), new(0xFF4BE8A0), part),
            LensKind.Travel => MapTheme.Mix(new(0xFF34588C), new(0xFF8FD0FF), part),

            // As in SMT: green is easy to attack.
            LensKind.Sovereignty => part < 0.5f ? MapTheme.Mix(new(0xFF3FB05A), new(0xFFE3C93A), part * 2) : MapTheme.Mix(new(0xFFE3C93A), new(0xFFD23B3B), (part * 2) - 1),
            LensKind.Distance => MapTheme.Mix(new(0xFFE6EDF5), new(0xFF55677D), part),
            LensKind.Upgrades => MapTheme.Mix(new(0xFF4E7A2E), new(0xFFA6F04A), part),
            LensKind.Insurgency => MapTheme.Mix(new(0xFF6E5A8A), new(0xFFE05CC0), part),
            _ => new(0xFF7A8A9C),
        };
    }

    /// <summary>A colour for an owner. Always the same one, and those of neighbours are usually far apart.</summary>
    public static SKColor OfOwner(long id)
    {
        // Steps of the golden angle spread any row of numbers over the circle.
        double turn = (id * 0.6180339887498949) % 1;
        return SKColor.FromHsl((float)(turn * 360), 62 + (id % 3 * 12), 52 + (id % 5 * 3));
    }

    /// <summary>The colour of an owner while another one stands out: still there, but quiet.</summary>
    public static SKColor Quiet(SKColor owner) => MapTheme.Mix(owner, new(0xFF5A646E), 0.8f);

    /// <summary>One that is made up for any faction but the four empires.</summary>
    public static SKColor OfFaction(FactionId faction) => OfEmpire(faction) ?? OfOwner(faction.Value);

    /// <summary>The four empires of faction warfare, near the colours of their own pages. Null for other factions.</summary>
    public static SKColor? OfEmpire(FactionId faction) => faction.Value switch
    {
        500001 => new(0xFF4A9BD9),
        500002 => new(0xFFC4553B),
        500003 => new(0xFFD9B23A),
        500004 => new(0xFF4FAE6B),
        _ => null,
    };

    /// <summary>The colours of the damage that each storm makes worse, as in the game.</summary>
    public static SKColor OfStorm(StormKind kind) => kind switch
    {
        StormKind.Electric => new(0xFF3D8BFF),
        StormKind.Exotic => new(0xFFB8C4D0),
        StormKind.Gamma => new(0xFFE89A2C),
        _ => new(0xFFE0483C),
    };

    /// <summary>From the worst enemy to the best friend: the colours that EVE uses.</summary>
    /// <param name="level">From -2 to 2.</param>
    public static SKColor OfStanding(int level) => level switch
    {
        <= -2 => new(0xFFC01616),
        -1 => new(0xFFFF7A1A),
        0 => new(0xFF8A94A0),
        1 => new(0xFF4C9AFF),
        _ => new(0xFF1D3FBF),
    };

    /// <summary>The same colours in shades that can be read as text. The app has them too, in Theme/Tokens.axaml. Null for neutral, which keeps the usual colour.</summary>
    /// <param name="isDark">What the text stands on.</param>
    public static SKColor? OfStandingText(StandingLevel level, bool isDark) => level switch
    {
        StandingLevel.Terrible => new(isDark ? 0xFFFF7070 : 0xFFC01616),
        StandingLevel.Bad => new(isDark ? 0xFFFFA04D : 0xFF9E4A00),
        StandingLevel.Good => new(isDark ? 0xFF6EDCFF : 0xFF0A6CAD),
        StandingLevel.Excellent => new(isDark ? 0xFF8CA8FF : 0xFF1D3FBF),
        _ => null,
    };
}

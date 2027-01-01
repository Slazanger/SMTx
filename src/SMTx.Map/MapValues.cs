using System.Collections.Immutable;
using SkiaSharp;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Core.Universe;

namespace SMTx.Map;

/// <summary>What each system's value is about (decision 0004). Saved with each map, so never rename a member.</summary>
public enum ValueKind
{
    Security,

    /// <summary>Recent kills.</summary>
    Intel,

    /// <summary>NPC kills.</summary>
    Ratting,

    /// <summary>The activity defence multiplier.</summary>
    Sovereignty,

    /// <summary>Jumps.</summary>
    Travel,

    /// <summary>Faction warfare: how far the attackers have got.</summary>
    War,

    /// <summary>How corrupted a system is.</summary>
    Insurgency,

    /// <summary>How many jumps away a system is. Only for overlays, which always have a character to count from.</summary>
    Distance,

    /// <summary>How many of a Sovereignty Hub's upgrades are online.</summary>
    Upgrades,

    /// <summary>The active character's standing towards the owner.</summary>
    Standings,

    /// <summary>Who holds a system, in the owner's colour.</summary>
    Owner,
}

/// <summary>What the background under the systems shows. Only one at a time, in muted colours. Saved with each map, so never rename a member.</summary>
public enum BackgroundKind
{
    None,
    Owner,
    Standings,

    /// <summary>Hubs that are vulnerable now or soon, and fights over them.</summary>
    Timers,
    Incursions,

    /// <summary>Whether there were more or fewer NPC kills than an hour ago.</summary>
    NpcChange,

    /// <summary>Who holds a system in faction warfare, stronger at the front.</summary>
    Occupier,

    /// <summary>Metaliminal storms, stronger near their centre.</summary>
    Storms,
}

/// <summary>An alliance's ticker, with the standing that determines its colour.</summary>
public readonly record struct TickerMark(string Text, StandingLevel Level);

/// <param name="Text">Short enough for a pill: four characters. Empty to show only a colour.</param>
/// <param name="Extra">A second value, shown on the card. Null for the constellation's name.</param>
/// <param name="Ticker">The start of <paramref name="Extra"/>, if it has its own colour.</param>
/// <param name="Logo">An image file, shown on the card in place of the text. Only for values without text. The same picture must always be the same object.</param>
public readonly record struct SystemValue(SystemId System, string Text, SKColor Colour, string? Extra = null, TickerMark? Ticker = null, byte[]? Logo = null);

/// <param name="Colour">Its alpha is the strength.</param>
/// <param name="IsOutlined">All outlined marks together are surrounded by a bright line.</param>
public readonly record struct BackgroundMark(SystemId System, SKColor Colour, bool IsOutlined = false);

/// <param name="Level">The standing towards the alliance named in the text. Neutral for anything else.</param>
public readonly record struct ConstellationTotal(ConstellationId Constellation, string Text, StandingLevel Level = StandingLevel.Neutral);

/// <summary>
/// What one map shows about its systems instead of their security. Immutable. Systems without a value are muted, because zero and normal values are left out.
/// </summary>
public sealed record MapValues(ValueKind Kind, ImmutableArray<SystemValue> Values, ImmutableArray<ConstellationTotal> Totals, ImmutableArray<BackgroundMark> Background)
{
    public static MapValues Security { get; } = new(ValueKind.Security, [], [], []);
}

/// <summary>
/// The colours of values. Like the security colours, they are not part of a colour scheme. The number is shown as well, so nobody has to tell colours
/// apart. Only standings and owners have no number.
/// </summary>
public static class ValueColours
{
    public static readonly SKColor Soon = new(0xFFFFA62B), Now = new(0xFFFF4B4B), Campaign = new(0xFFE04BD8), Incursion = new(0xFFE0B040), More = new(0xFF3E9BFF), Fewer = new(0xFFFF8A3D);

    /// <param name="level">From 0 to 1.</param>
    public static SKColor Of(ValueKind kind, double level)
    {
        float part = (float)Math.Clamp(level, 0, 1);
        return kind switch
        {
            ValueKind.Intel => MapTheme.Mix(new(0xFFE8C547), new(0xFFE03131), part),
            ValueKind.Ratting => MapTheme.Mix(new(0xFF2B6B57), new(0xFF4BE8A0), part),
            ValueKind.Travel => MapTheme.Mix(new(0xFF34588C), new(0xFF8FD0FF), part),

            // As in SMT: green is easy to attack.
            ValueKind.Sovereignty => part < 0.5f ? MapTheme.Mix(new(0xFF3FB05A), new(0xFFE3C93A), part * 2) : MapTheme.Mix(new(0xFFE3C93A), new(0xFFD23B3B), (part * 2) - 1),
            ValueKind.Distance => MapTheme.Mix(new(0xFFE6EDF5), new(0xFF55677D), part),
            ValueKind.Upgrades => MapTheme.Mix(new(0xFF4E7A2E), new(0xFFA6F04A), part),
            ValueKind.Insurgency => MapTheme.Mix(new(0xFF6E5A8A), new(0xFFE05CC0), part),
            _ => new(0xFF7A8A9C),
        };
    }

    /// <summary>A colour for an owner. Always the same for that owner, and usually very different from its neighbours' colours.</summary>
    public static SKColor OfOwner(long id)
    {
        // Steps of the golden angle spread any series of numbers around the colour wheel.
        double turn = (id * 0.6180339887498949) % 1;
        return SKColor.FromHsl((float)(turn * 360), 62 + (id % 3 * 12), 52 + (id % 5 * 3));
    }

    /// <summary>An owner's colour while another owner is highlighted: still visible, but subdued.</summary>
    public static SKColor Quiet(SKColor owner) => MapTheme.Mix(owner, new(0xFF5A646E), 0.8f);

    /// <summary>A generated colour for any faction other than the four empires.</summary>
    public static SKColor OfFaction(FactionId faction) => OfEmpire(faction) ?? OfOwner(faction.Value);

    /// <summary>The four empires of faction warfare, in colours close to those of their own pages. Null for other factions.</summary>
    public static SKColor? OfEmpire(FactionId faction) => faction.Value switch
    {
        500001 => new(0xFF4A9BD9),
        500002 => new(0xFFC4553B),
        500003 => new(0xFFD9B23A),
        500004 => new(0xFF4FAE6B),
        _ => null,
    };

    /// <summary>The colour of the damage type that each storm makes worse, as in the game.</summary>
    public static SKColor OfStorm(StormKind kind) => kind switch
    {
        StormKind.Electric => new(0xFF3D8BFF),
        StormKind.Exotic => new(0xFFB8C4D0),
        StormKind.Gamma => new(0xFFE89A2C),
        _ => new(0xFFE0483C),
    };

    /// <summary>From worst enemy to best friend, in the colours that EVE uses.</summary>
    /// <param name="level">From -2 to 2.</param>
    public static SKColor OfStanding(int level) => level switch
    {
        <= -2 => new(0xFFC01616),
        -1 => new(0xFFFF7A1A),
        0 => new(0xFF8A94A0),
        1 => new(0xFF4C9AFF),
        _ => new(0xFF1D3FBF),
    };

    /// <summary>
    /// The same colours in shades that are readable as text. The app also has them, in Theme/Tokens.axaml. Null for neutral, which keeps the usual colour.
    /// </summary>
    /// <param name="isDark">Whether the background behind the text is dark.</param>
    public static SKColor? OfStandingText(StandingLevel level, bool isDark) => level switch
    {
        StandingLevel.Terrible => new(isDark ? 0xFFFF7070 : 0xFFC01616),
        StandingLevel.Bad => new(isDark ? 0xFFFFA04D : 0xFF9E4A00),
        StandingLevel.Good => new(isDark ? 0xFF6EDCFF : 0xFF0A6CAD),
        StandingLevel.Excellent => new(isDark ? 0xFF8CA8FF : 0xFF1D3FBF),
        _ => null,
    };
}

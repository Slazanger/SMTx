using SkiaSharp;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Map;

namespace SMTx.App.Live;

/// <summary>An owner's colour, as saved.</summary>
/// <param name="Colour">As a number, with alpha first.</param>
/// <param name="Seen">When the logo was last checked.</param>
public sealed record SavedColour(uint Colour, DateTimeOffset Seen);

/// <summary>
/// The colour of every alliance and faction on the maps and in the lists: the main colour of its logo. Colours are saved, so that a restart neither requests
/// every logo again nor
/// makes the colours change as logos arrive. Use it on the UI thread.
/// </summary>
/// <param name="logoOf">Returns an image file, or null if there is none yet, in which case it is requested.</param>
/// <param name="factionLogoOf">The same for factions.</param>
internal sealed class OwnerColours(Func<AllianceId, byte[]?> logoOf, Func<FactionId, byte[]?> factionLogoOf, TimeProvider time)
{
    /// <summary>No alliance has this ID. The server answers with the default logo that every alliance has until it submits its own, which many never do.</summary>
    internal static readonly AllianceId Nobody = new(1);

    private static readonly TimeSpan RetentionPeriod = TimeSpan.FromDays(30);
    private readonly Dictionary<long, SavedColour> _known = [];

    /// <summary>The colours to save.</summary>
    public Dictionary<long, SavedColour> Known => _known.Where(colour => IsFresh(colour.Value)).ToDictionary();

    public void Remember(IEnumerable<KeyValuePair<long, SavedColour>> colours)
    {
        foreach (var (id, colour) in colours.Where(colour => IsFresh(colour.Value)))
        {
            _known.TryAdd(id, colour);
        }
    }

    /// <summary>A colour derived from the ID is used until the logo arrives, and for alliances without a logo of their own.</summary>
    public SKColor Of(AllianceId alliance) => Of(alliance.Value, () =>
    {
        // Call both, so that both are requested if either is missing.
        byte[]? logo = logoOf(alliance), usual = logoOf(Nobody);
        return logo is null || usual is null ? null : (logo, !logo.AsSpan().SequenceEqual(usual));
    });

    /// <summary>The four empires have fixed colours, the same as in faction warfare.</summary>
    public SKColor Of(FactionId faction) =>
        ValueColours.OfEmpire(faction) ?? Of(faction.Value, () => factionLogoOf(faction) is { } logo ? (logo, true) : null);

    /// <param name="find">The logo, and whether it is the owner's own. Null while that is unknown.</param>
    private SKColor Of(long id, Func<(byte[] Logo, bool IsOwn)?> find)
    {
        var known = _known.GetValueOrDefault(id);
        if (known is not null && IsFresh(known))
        {
            return new SKColor(known.Colour);
        }

        if (find() is not { } found)
        {
            return known is null ? ValueColours.OfOwner(id) : new SKColor(known.Colour);
        }

        var colour = found.IsOwn && LogoColours.MainOf(found.Logo) is { } main ? Distinguish(main, id) : ValueColours.OfOwner(id);
        _known[id] = new SavedColour((uint)colour, time.GetUtcNow());
        return colour;
    }

    /// <summary>Many logos are black and white. Neighbours with nearly the same grey would look like one owner, so some greys are made slightly lighter.</summary>
    private static SKColor Distinguish(SKColor colour, long id)
    {
        if (colour.Red != colour.Green || colour.Green != colour.Blue)
        {
            return colour;
        }

        byte grey = (byte)Math.Min(255, colour.Red + (id % 4 * 6));
        return new SKColor(grey, grey, grey);
    }

    private bool IsFresh(SavedColour colour) => time.GetUtcNow() - colour.Seen < RetentionPeriod;
}

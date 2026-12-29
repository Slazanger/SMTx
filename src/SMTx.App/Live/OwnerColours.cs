using SkiaSharp;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Map;

namespace SMTx.App.Live;

/// <summary>The colour of an owner, to save.</summary>
/// <param name="Colour">With the alpha first, as a number.</param>
/// <param name="Seen">When its logo was looked at.</param>
public sealed record SavedColour(uint Colour, DateTimeOffset Seen);

/// <summary>
/// The colour that every alliance and faction has on the maps and in the lists: the main one of its logo. It is kept, so that a restart neither asks for all logos again nor
/// changes the colours while they arrive. Use it on the UI thread.
/// </summary>
/// <param name="logoOf">An image file, or null while there is none. It is asked for then.</param>
/// <param name="factionLogoOf">The same for factions.</param>
internal sealed class OwnerColours(Func<AllianceId, byte[]?> logoOf, Func<FactionId, byte[]?> factionLogoOf, TimeProvider time)
{
    /// <summary>Nobody has this ID. The server answers with the picture that every alliance has until it sends in its own, and many never do.</summary>
    internal static readonly AllianceId Nobody = new(1);

    private static readonly TimeSpan KeptFor = TimeSpan.FromDays(30);
    private readonly Dictionary<long, SavedColour> _known = [];

    /// <summary>What to save.</summary>
    public Dictionary<long, SavedColour> Known => _known.Where(colour => IsFresh(colour.Value)).ToDictionary();

    public void Remember(IEnumerable<KeyValuePair<long, SavedColour>> colours)
    {
        foreach (var (id, colour) in colours.Where(colour => IsFresh(colour.Value)))
        {
            _known.TryAdd(id, colour);
        }
    }

    /// <summary>One that is made up from the ID stands in while the logo is not there, and for those that have none of their own.</summary>
    public SKColor Of(AllianceId alliance) => Of(alliance.Value, () =>
    {
        // Both are asked for, whichever is missing.
        byte[]? logo = logoOf(alliance), usual = logoOf(Nobody);
        return logo is null || usual is null ? null : (logo, !logo.AsSpan().SequenceEqual(usual));
    });

    /// <summary>The four empires have colours of their own, the same as in faction warfare.</summary>
    public SKColor Of(FactionId faction) =>
        LensColours.OfEmpire(faction) ?? Of(faction.Value, () => factionLogoOf(faction) is { } logo ? (logo, true) : null);

    /// <param name="find">The logo, and whether it is the owner's own. Null while that is not known.</param>
    private SKColor Of(long id, Func<(byte[] Logo, bool IsOwn)?> find)
    {
        var known = _known.GetValueOrDefault(id);
        if (known is not null && IsFresh(known))
        {
            return new SKColor(known.Colour);
        }

        if (find() is not { } found)
        {
            return known is null ? LensColours.OfOwner(id) : new SKColor(known.Colour);
        }

        var colour = found.IsOwn && LogoColours.MainOf(found.Logo) is { } main ? Told(main, id) : LensColours.OfOwner(id);
        _known[id] = new SavedColour((uint)colour, time.GetUtcNow());
        return colour;
    }

    /// <summary>Many logos are black and white. Neighbours with greys that are nearly the same would look like one owner, so each is made a little lighter or not.</summary>
    private static SKColor Told(SKColor colour, long id)
    {
        if (colour.Red != colour.Green || colour.Green != colour.Blue)
        {
            return colour;
        }

        byte grey = (byte)Math.Min(255, colour.Red + (id % 4 * 6));
        return new SKColor(grey, grey, grey);
    }

    private bool IsFresh(SavedColour colour) => time.GetUtcNow() - colour.Seen < KeptFor;
}

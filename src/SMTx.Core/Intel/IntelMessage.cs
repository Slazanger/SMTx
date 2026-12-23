using System.Collections.Immutable;
using SMTx.Core.Maps;
using SMTx.Core.Ships;

namespace SMTx.Core.Intel;

public enum IntelPartKind
{
    /// <summary>Not recognised. Shown as it is.</summary>
    Text,

    /// <summary>Where it happens.</summary>
    System,

    /// <summary>The gate to a system, which is not the system where it happens.</summary>
    Gate,

    /// <summary>Always a guess: only EVE itself knows who exists.</summary>
    Pilot,

    Ship,

    /// <summary>A kind of ship, such as "interceptor".</summary>
    ShipClass,

    /// <summary>How many there are.</summary>
    Count,

    Clear,

    /// <summary>Known to be there, but not seen on grid or on scan.</summary>
    NoVisual,

    /// <summary>Asks for a report, such as "status".</summary>
    Request,

    /// <summary>The address of a page.</summary>
    Link,
}

/// <summary>Part of a chat message and what it means.</summary>
/// <param name="Start">Where it is in the text. All parts together are the whole text.</param>
/// <param name="System">For systems and gates.</param>
/// <param name="Count">For counts.</param>
/// <param name="IsMore">For counts: "+5", which comes on top of whoever is named.</param>
/// <param name="IsClear">For systems: what is said about it is that nobody is there.</param>
/// <param name="IsGuess">Probably right, but the text does not say it for certain. The player must be able to see that.</param>
public readonly record struct IntelPart(
    IntelPartKind Kind, int Start, int Length, SystemId? System = null, ShipId? Ship = null, int Count = 0, bool IsMore = false, bool IsClear = false, bool IsGuess = false)
{
    public int End => Start + Length;
}

/// <summary>One line of an intel channel, taken apart.</summary>
/// <param name="IsQuestion">Asks about a system and says nothing about who is there.</param>
public sealed record IntelMessage(string Sender, string Text, DateTimeOffset Time, ImmutableArray<IntelPart> Parts, bool IsQuestion)
{
    public bool Has(IntelPartKind kind)
    {
        foreach (var part in Parts)
        {
            if (part.Kind == kind)
            {
                return true;
            }
        }

        return false;
    }

    public string TextOf(IntelPart part) => Text.Substring(part.Start, part.Length);

    /// <summary>Says something about hostiles, even if not where.</summary>
    public bool HasFacts => Has(IntelPartKind.Pilot) || Has(IntelPartKind.Ship) || Has(IntelPartKind.ShipClass) || Has(IntelPartKind.Count) || Has(IntelPartKind.NoVisual);
}

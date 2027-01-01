using System.Globalization;

namespace SMTx.Core.Characters;

/// <summary>A character's ID, which EVE includes in the names of its log files.</summary>
public readonly record struct CharacterId(long Value)
{
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}

using System.Collections.Immutable;
using System.Text.RegularExpressions;

namespace SMTx.Core.Scans;

/// <summary>The names from the list of pilots of a chat, one on each line.</summary>
public static partial class LocalList
{
    /// <summary>A system never has more pilots than this in practice.</summary>
    public const int Most = 3000;

    /// <summary>
    /// The names, or none if the text is something else. The names go to EVE, so this is strict: every line has to be a possible name, and there have to be two.
    /// Whatever else the player copied before, such as a password, stays on this computer.
    /// </summary>
    public static ImmutableArray<string> Read(string text)
    {
        string[] lines = text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return lines.Length is >= 2 and <= Most && lines.All(line => line.Length is >= 3 and <= 37 && Name().IsMatch(line)) ? [.. lines.Distinct(StringComparer.OrdinalIgnoreCase)] : [];
    }

    // At most two spaces, and nothing at the ends but letters and digits. An older name can end with a dot.
    [GeneratedRegex(@"^[\p{L}\p{N}'][\p{L}\p{N}'.\-]*( [\p{L}\p{N}'.\-]+){0,2}$")]
    private static partial Regex Name();
}

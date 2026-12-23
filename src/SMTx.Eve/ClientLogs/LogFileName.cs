using System.Globalization;
using System.Text.RegularExpressions;
using SMTx.Core.Characters;

namespace SMTx.Eve.ClientLogs;

/// <summary>What the name of a log file says: "Channel_20261223_180000_90000001.txt", and without a channel for game logs.</summary>
/// <param name="Channel">With characters that files cannot have replaced. Empty for game logs.</param>
/// <param name="Started">When the client was started, in UTC.</param>
internal readonly partial record struct LogFileName(string Channel, DateTimeOffset Started, CharacterId? Character)
{
    public static LogFileName? Parse(string fileName)
    {
        // From the right, because the name of a channel can have underscores too.
        if (Pattern().Match(fileName) is not { Success: true } match
            || !DateTimeOffset.TryParseExact(match.Groups["time"].Value, "yyyyMMdd_HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var started))
        {
            return null;
        }

        CharacterId? character = long.TryParse(match.Groups["id"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out long id) ? new(id) : null;
        return new LogFileName(match.Groups["channel"].Value, started, character);
    }

    [GeneratedRegex(@"^(?:(?<channel>.+)_)?(?<time>\d{8}_\d{6})(?:_(?<id>\d+))?\.txt$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}

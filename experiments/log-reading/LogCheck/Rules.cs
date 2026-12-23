using System.Globalization;
using System.Text.RegularExpressions;

namespace LogCheck;

/// <summary>The rules under test, from docs/legacy-notes.md.</summary>
internal static partial class Rules
{
    [GeneratedRegex(@"_\d{8}_\d{6}_\d+\.txt$")]
    public static partial Regex ChatFileName();

    [GeneratedRegex(@"^\d{8}_\d{6}(_\d+)?\.txt$")]
    public static partial Regex GameFileName();

    [GeneratedRegex(@"^\[ (\d{4}\.\d\d\.\d\d \d\d:\d\d:\d\d) \] ")]
    public static partial Regex TimedLine();

    [GeneratedRegex(@"^\[ [\d.]+ [\d:]+ \] EVE System > Channel changed to Local : (.+)$")]
    private static partial Regex LocalChange();

    public static string? SystemFrom(string line) =>
        LocalChange().Match(line) is { Success: true } match ? match.Groups[1].Value.Trim().TrimEnd('*') : null;

    public static bool HasListener(IEnumerable<string> lines) =>
        lines.Take(20).Any(line => line.TrimStart().StartsWith("Listener:", StringComparison.Ordinal));

    public static bool HasHeaderEnd(IEnumerable<string> lines) =>
        lines.Take(20).Count(line => line.TrimStart().StartsWith("---", StringComparison.Ordinal)) >= 2;

    public static DateTimeOffset? TimeOf(string line) =>
        TimedLine().Match(line) is { Success: true } match
            ? DateTimeOffset.ParseExact(match.Groups[1].Value, "yyyy.MM.dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal)
            : null;
}

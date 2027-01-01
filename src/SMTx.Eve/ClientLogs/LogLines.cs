using System.Collections.Frozen;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using SMTx.Core.Maps;

namespace SMTx.Eve.ClientLogs;

/// <summary>The first lines of a log file, between two rows of dashes.</summary>
/// <param name="Channel">The full name of the channel. Empty for game logs.</param>
/// <param name="IsLocal">This is the Local channel, whatever it is called in the client's language.</param>
internal sealed record LogHeader(string Channel, string Listener, bool IsLocal)
{
    /// <summary>
    /// Reads the header. Clients in other languages translate the labels, so if there is no "Listener:", the order of the fields is used: the channel's ID and
    /// name, then the listener, or the listener first in a game log. Null if it names nobody: EVE also writes a game log before a character is chosen.
    /// The first field of such a log is the time the client started, which can be told from a name by its colon.
    /// </summary>
    public static LogHeader? Read(IEnumerable<string> lines, bool chat)
    {
        var fields = new List<(string Label, string Value)>();
        foreach (string line in lines)
        {
            int colon = line.IndexOfAny([':', '：']);
            if (colon > 0)
            {
                fields.Add((line[..colon].Trim(), line[(colon + 1)..].Trim()));
            }
        }

        int listener = fields.FindIndex(field => field.Label == "Listener");
        listener = listener >= 0 ? listener : chat ? 2 : 0;
        if (listener >= fields.Count || fields[listener].Value.Length == 0 || fields[listener].Value.Contains(':'))
        {
            return null;
        }

        string id = chat && listener >= 2 ? fields[listener - 2].Value : "", name = chat && listener >= 1 ? fields[listener - 1].Value : "";
        return new LogHeader(name, fields[listener].Value, name == "Local" || id.StartsWith("local", StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>Parses single log lines.</summary>
internal static partial class LogLines
{
    // What the client calls itself in chat. The English name is certain. The others have not been confirmed with a real log.
    private static readonly FrozenSet<string> Client =
        new[] { "EVE System", "EVE-System", "Système EVE", "Sistema EVE", "EVEシステム", "EVE システム", "EVE 시스템", "Система EVE", "EVE系统" }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    public static bool IsDashes(string line) => line.AsSpan().TrimStart().StartsWith("---");

    public static (DateTimeOffset Time, string Sender, string Text)? Chat(string line) =>
        ChatPattern().Match(line) is { Success: true } match && Time(match) is { } time ? (time, match.Groups["sender"].Value, match.Groups["text"].Value.Trim()) : null;

    /// <summary>True for messages from the client itself, such as the message of the day. Players cannot have these names.</summary>
    public static bool IsClient(string sender) => Client.Contains(sender);

    /// <summary>
    /// The system in "Channel changed to Local : Jita". In other languages, only the end is checked: it must be the name of a system.
    /// </summary>
    public static (string Name, SystemId? System)? Arrival(string sender, string text, SystemNames names)
    {
        int colon = text.LastIndexOfAny([':', '：']);
        if (!IsClient(sender) || colon < 0)
        {
            return null;
        }

        string name = text[(colon + 1)..].Trim().TrimEnd('*').TrimEnd();
        var system = names.Find(name);
        return name.Length > 0 && (system is not null || text.StartsWith("Channel changed to Local", StringComparison.Ordinal)) ? (name, system) : null;
    }

    public static (DateTimeOffset Time, string Kind, string Text, bool Incoming)? Game(string line)
    {
        if (GamePattern().Match(line) is not { Success: true } match || Time(match) is not { } time)
        {
            return null;
        }

        string marked = match.Groups["text"].Value, kind = match.Groups["kind"].Value;
        bool incoming = kind == "combat" && marked.TrimStart().StartsWith("<color=0xffcc0000>", StringComparison.OrdinalIgnoreCase);
        return (time, kind, WithoutMarkup(marked), incoming);
    }

    /// <summary>EVE's tags are short and start with a letter or a slash, so "a &lt; b" in a chat message is kept.</summary>
    private static string WithoutMarkup(string text) => WebUtility.HtmlDecode(Markup().Replace(text, "")).Trim();

    private static DateTimeOffset? Time(Match match) =>
        DateTimeOffset.TryParseExact(match.Groups["time"].Value, "yyyy.MM.dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time) ? time : null;

    [GeneratedRegex(@"^\uFEFF?\[ (?<time>[\d.]+ [\d:]+) \] (?<sender>[^>]+?) > (?<text>.*)$")]
    private static partial Regex ChatPattern();

    [GeneratedRegex(@"^\[ (?<time>[\d.]+ [\d:]+) \] \((?<kind>[^)]*)\)(?<text>.*)$")]
    private static partial Regex GamePattern();

    [GeneratedRegex("</?[A-Za-z][^<>]*>")]
    private static partial Regex Markup();
}

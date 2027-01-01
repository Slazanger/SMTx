using System.Buffers;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.RegularExpressions;
using SMTx.Core.Maps;
using SMTx.Core.Ships;

namespace SMTx.Core.Intel;

/// <summary>
/// Works out what a chat message says. EVE puts two spaces between names that were dragged into chat, and clients in other languages add
/// an asterisk after them. Both help to tell names from other words.
/// </summary>
public sealed partial class IntelParser(SystemNames systems, ShipNames ships)
{
    private const int LongestPilotName = 37;
    private static readonly SearchValues<char> DigitsAndHyphen = SearchValues.Create("0123456789-");

    /// <param name="nearest">
    /// Picks one of several systems that a short form such as "1DQ" can mean, usually the one nearest to the player. Null if none is nearby.
    /// </param>
    public IntelMessage Parse(string sender, string text, DateTimeOffset time, IntelFilters filters, Func<IReadOnlySet<SystemId>, SystemId?>? nearest = null)
    {
        var words = Words(text, filters);
        int longest = Math.Max(Math.Max(systems.MostWords, ships.MostWords), filters.ClearWords.Select(clear => clear.Trim().Count(c => c == ' ') + 1).DefaultIfEmpty(0).Max());
        var parts = new List<IntelPart>();
        for (int i = 0; i < words.Count;)
        {
            i += Recognise(i);
        }

        MarkGates(words, parts);
        AddPilots(text, words, parts);
        parts = MarkClear(text, words, parts);
        parts.Sort((a, b) => a.Start.CompareTo(b.Start));
        return new IntelMessage(sender, text, time, WithText(text, parts), IsQuestion(text, parts));

        // The number of words recognised.
        int Recognise(int i)
        {
            var word = words[i];
            if (word.IsLink)
            {
                return Add(IntelPartKind.Link, 1);
            }

            // Longest name first: "Caldari Navy Hookbill" before anything shorter.
            for (int count = Math.Min(longest, words.Count - i); count > 0; count--)
            {
                if (!AreTogether(i, count))
                {
                    continue;
                }

                string name = text[word.Start..words[i + count - 1].End];
                if (filters.ClearWords.Any(clear => string.Equals(clear.Trim(), name, StringComparison.OrdinalIgnoreCase)))
                {
                    // "Not clear" means the opposite.
                    return i > 0 && IntelWords.Not.Contains(words[i - 1].Text) ? count : Add(IntelPartKind.Clear, count);
                }

                var named = systems.Named(name);
                if (named.Length > 0 && !IsPartOfPilotName(i, count))
                {
                    var system = named.Length == 1 ? named[0] : nearest?.Invoke(named.ToHashSet()) ?? named[0];
                    return Add(new IntelPart(IntelPartKind.System, 0, 0, system, IsGuess: named.Length > 1), count);
                }

                if (ships.Find(name) is { } ship && !IsPartOfPilotName(i, count))
                {
                    return Add(new IntelPart(IntelPartKind.Ship, 0, 0, Ship: ship.Id), count);
                }

                if (ships.IsClass(name) && !IsPartOfPilotName(i, count))
                {
                    return Add(IntelPartKind.ShipClass, count);
                }

                if (count == 2 && IntelWords.NoVisualPairs.Contains(name))
                {
                    return Add(IntelPartKind.NoVisual, 2);
                }
            }

            if (IntelWords.NoVisual.Contains(word.Text))
            {
                return Add(IntelPartKind.NoVisual, 1);
            }

            if (IntelWords.Request.Contains(word.Text))
            {
                return Add(IntelPartKind.Request, 1);
            }

            if (Count(i) is { } found)
            {
                return Add(new IntelPart(IntelPartKind.Count, 0, 0, Count: found.Count, IsMore: found.IsMore), 1);
            }

            return !IsPartOfPilotName(i, 1) && ShortForm(word) is { } guess ? Add(new IntelPart(IntelPartKind.System, 0, 0, guess, IsGuess: true), 1) : 1;

            int Add(object what, int count)
            {
                var part = what is IntelPart made ? made : new IntelPart((IntelPartKind)what, 0, 0);
                parts.Add(part with { Start = word.Start, Length = words[i + count - 1].End - word.Start });
                return count;
            }
        }

        // Separated by one space, or by nothing in Chinese and Japanese.
        bool AreTogether(int first, int count)
        {
            for (int i = first; i < first + count - 1; i++)
            {
                if (words[i].IsStarred || words[i + 1].Start - words[i].End > 1 || (words[i + 1].Start > words[i].End && text[words[i].End] != ' '))
                {
                    return false;
                }
            }

            return true;
        }

        // "Raven Example" between double spaces is a pilot, not a Raven.
        bool IsPartOfPilotName(int first, int count)
        {
            int from = first, to = first + count - 1;
            while (from > 0 && AreTogether(from - 1, 2))
            {
                from--;
            }

            while (to < words.Count - 1 && AreTogether(to, 2))
            {
                to++;
            }

            if (to - from + 1 == count || to - from > 2 || !text.Contains("  ", StringComparison.Ordinal) || words[first + count - 1].IsStarred)
            {
                return false;
            }

            for (int i = from; i <= to; i++)
            {
                if (!char.IsUpper(words[i].Text[0]) || words[i].Text.AsSpan().ContainsAny(DigitsAndHyphen) || (i < first || i >= first + count ? IsKnown(words[i].Text) : false))
                {
                    return false;
                }
            }

            return true;
        }

        bool IsKnown(string word) =>
            systems.Named(word).Length > 0 || ships.Find(word) is not null || ships.IsClass(word) || IntelWords.Gate.Contains(word) || IntelWords.NoVisual.Contains(word)
            || IntelWords.Request.Contains(word) || IntelWords.Hostiles.Contains(word) || filters.ClearWords.Contains(word, StringComparer.OrdinalIgnoreCase);

        (int Count, bool IsMore)? Count(int i)
        {
            if (CountPattern().Match(words[i].Text) is not { Success: true } match
                || !int.TryParse(match.Groups["n"].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out int count) || count is 0 or > 5000)
            {
                return null;
            }

            if (match.Groups["plus"].Success || match.Groups["times"].Success)
            {
                return (count, match.Groups["plus"].Success);
            }

            // "+ 5" with a space.
            if (i > 0 && words[i - 1].Text == "+" && words[i].Start - words[i - 1].End == 1)
            {
                return (count, true);
            }

            // A bare number only counts something when it is next to a word that can be counted, or at the end after a system.
            bool counted = i + 1 < words.Count && (IntelWords.Hostiles.Contains(words[i + 1].Text) || ships.Find(words[i + 1].Text) is not null || ships.IsClass(words[i + 1].Text));
            bool last = i == words.Count - 1 && parts.Count > 0 && parts[^1] is { Kind: IntelPartKind.System } before && before.End == words[i - 1].End;
            return counted || last ? (count, false) : null;
        }

        // Null-sec names are codes with a hyphen. Players only write the beginning of them.
        SystemId? ShortForm(Word word)
        {
            if (word.Text.Length < 3 || !word.Text.Any(char.IsAsciiLetter) || IntelWords.NotShortForms.Contains(word.Text) || !word.Text.All(c => char.IsAsciiLetterOrDigit(c) || c == '-') || Quantity().IsMatch(word.Text))
            {
                return null;
            }

            var found = systems.StartingWith(word.Text);
            return found.Count switch { 0 => null, 1 => found.Single(), _ => nearest?.Invoke(found) };
        }
    }

    private List<Word> Words(string text, IntelFilters filters)
    {
        var words = new List<Word>();
        foreach (Match match in WordPattern().Matches(text))
        {
            if (match.Groups["link"].Success)
            {
                words.Add(new Word(match.Value, match.Index, IsStarred: false, IsLink: true));
                continue;
            }

            if (match.Value[0] >= '\u2E80')
            {
                AddWithoutSpaces(match.Value, match.Index);
                continue;
            }

            // Dots and similar characters are only part of a name in the middle of it.
            var kept = match.ValueSpan.Trim(".:'=<>~|#");
            if (kept.Length > 0 && kept is not "-")
            {
                int start = match.Index + match.ValueSpan.IndexOf(kept, StringComparison.Ordinal), end = start + kept.Length;
                words.Add(new Word(kept.ToString(), start, end < text.Length && text[end] == '*', IsLink: false));
            }
        }

        return words;

        // Finds the names in "吉他有人", longest first. The rest is left as it is.
        void AddWithoutSpaces(string run, int start)
        {
            int from = 0;
            for (int at = 0; at < run.Length;)
            {
                int length = Math.Min(run.Length - at, 12);
                while (length > 0 && !IsName(run.Substring(at, length)))
                {
                    length--;
                }

                if (length == 0)
                {
                    at++;
                    continue;
                }

                AddRun(from, at);
                AddRun(at, at + length);
                from = at += length;
            }

            AddRun(from, run.Length);

            void AddRun(int first, int last)
            {
                if (last > first)
                {
                    int end = start + last;
                    words.Add(new Word(run[first..last], start + first, end < text.Length && text[end] == '*', IsLink: false));
                }
            }
        }

        bool IsName(string part) => (part.Length > 1 && (systems.Named(part).Length > 0 || ships.Find(part) is not null))
            || filters.ClearWords.Contains(part) || IntelWords.Gate.Contains(part);
    }

    /// <summary>"Hostile in Jita on the Perimeter gate": the system before the word "gate" is the gate's destination.</summary>
    private static void MarkGates(List<Word> words, List<IntelPart> parts)
    {
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i].Kind == IntelPartKind.System)
            {
                int next = words.FindIndex(word => word.Start >= parts[i].End);
                if (next >= 0 && IntelWords.Gate.Contains(words[next].Text) && words[next].Start - parts[i].End <= 3)
                {
                    parts[i] = parts[i] with { Kind = IntelPartKind.Gate, Length = words[next].End - parts[i].Start };
                }
            }
        }
    }

    private static void AddPilots(string text, List<Word> words, List<IntelPart> parts)
    {
        int start = 0;
        while (start < text.Length)
        {
            int end = text.IndexOf("  ", start, StringComparison.Ordinal);
            end = end < 0 ? text.Length : end;
            AddPilot(start, end);
            start = end;
            while (start < text.Length && text[start] == ' ')
            {
                start++;
            }
        }

        // Text between double spaces that is nothing else is a name. Free text can follow the last one.
        void AddPilot(int from, int to)
        {
            var own = words.Where(word => word.Start >= from && word.End <= to && !parts.Any(part => word.Start >= part.Start && word.End <= part.End)).ToList();
            var known = parts.Where(part => part.Start >= from && part.End <= to).ToList();
            if (own.Count is 0 or > 3 || (known.Count > 0 && known.Min(part => part.Start) < own[^1].End))
            {
                return;
            }

            int first = own[0].Start, last = own[^1].End;
            string name = text[first..last];

            // Text between two double spaces was dragged into the chat. Otherwise it has to look like a name, and appear in a context that makes sense for one.
            bool dragged = to < text.Length && known.Count == 0 && !(char.IsLower(name[0]) && own.Any(word => IntelWords.Common.Contains(word.Text)));
            bool looks = own.All(word => char.IsUpper(word.Text[0]) || char.IsAsciiDigit(word.Text[0])) || (own.Count == 1 && name.Any(char.IsAsciiDigit) && name.Any(char.IsAsciiLetter));
            bool alone = from == 0 && to == text.Length;
            bool beside = known.Any(part => part.Kind is IntelPartKind.Ship or IntelPartKind.NoVisual);
            if (name.Length is >= 3 and <= LongestPilotName && PilotName().IsMatch(name)
                && (dragged || (looks && (!alone || (beside && own.Count > 1))))
                && !own.Any(word => IntelWords.Hostiles.Contains(word.Text) || IntelWords.Gate.Contains(word.Text)))
            {
                parts.Add(new IntelPart(IntelPartKind.Pilot, first, last - first, IsGuess: true));
            }
        }
    }

    /// <summary>"Clear" applies to the systems in the same part of the sentence or, if none are named there, to all of them. It does not apply to
    /// systems where hostiles were just reported: "3 sabres in Perimeter, gate clear".</summary>
    private static List<IntelPart> MarkClear(string text, List<Word> words, List<IntelPart> parts)
    {
        if (!parts.Any(part => part.Kind == IntelPartKind.Clear))
        {
            return parts;
        }

        var breaks = Clause().Matches(text).Select(match => match.Index).Concat(words.Where(word => IntelWords.But.Contains(word.Text)).Select(word => word.Start)).Order().ToList();
        int ClauseOf(IntelPart part) => breaks.Count(at => at < part.Start);
        var clear = parts.Where(part => part.Kind == IntelPartKind.Clear).Select(ClauseOf).ToHashSet();
        bool alone = !parts.Any(part => part.Kind is IntelPartKind.System or IntelPartKind.Gate && clear.Contains(ClauseOf(part)));
        var hostile = parts.Where(part => part.Kind is IntelPartKind.Ship or IntelPartKind.ShipClass or IntelPartKind.Count or IntelPartKind.Pilot).Select(ClauseOf).ToHashSet();
        return [.. parts.Select(part => part.Kind == IntelPartKind.System && (clear.Contains(ClauseOf(part)) || (alone && !hostile.Contains(ClauseOf(part)))) ? part with { IsClear = true } : part)];
    }

    private static bool IsQuestion(string text, List<IntelPart> parts)
    {
        bool facts = parts.Any(part => part.Kind is IntelPartKind.Pilot or IntelPartKind.Ship or IntelPartKind.ShipClass or IntelPartKind.Count or IntelPartKind.NoVisual);
        bool clear = parts.Any(part => part.Kind == IntelPartKind.Clear);
        if (text.AsSpan().TrimEnd().EndsWith("?") || text.AsSpan().TrimEnd().EndsWith("？"))
        {
            return clear || !facts;
        }

        return !facts && !clear && parts.Any(part => part.Kind == IntelPartKind.Request);
    }

    private static ImmutableArray<IntelPart> WithText(string text, List<IntelPart> parts)
    {
        var all = ImmutableArray.CreateBuilder<IntelPart>();
        int at = 0;
        foreach (var part in parts)
        {
            if (part.Start > at)
            {
                all.Add(new IntelPart(IntelPartKind.Text, at, part.Start - at));
            }

            all.Add(part);
            at = part.End;
        }

        if (at < text.Length)
        {
            all.Add(new IntelPart(IntelPartKind.Text, at, text.Length - at));
        }

        return all.ToImmutable();
    }

    private readonly record struct Word(string Text, int Start, bool IsStarred, bool IsLink)
    {
        public int End => Start + Text.Length;
    }

    // Chinese and Japanese have no spaces, so a run of their characters is one word, separate from the Latin text around it.
    [GeneratedRegex(@"(?<link>(?:https?://|www\.)\S+)|[\u2E80-\u9FFF\uF900-\uFAFF々ー・]+|[^\s,;!?()\[\]{}""“”„«»/\\*？！，。；、（）\u2E80-\u9FFF\uF900-\uFAFF]+", RegexOptions.IgnoreCase)]
    private static partial Regex WordPattern();

    [GeneratedRegex(@"^(?<plus>\+)(?<n>\d+)$|^(?<n>\d+)(?<plus>\+)$|^(?<times>x)(?<n>\d+)$|^(?<n>\d+)(?<times>x)$|^(?<n>\d+)$", RegexOptions.IgnoreCase)]
    private static partial Regex CountPattern();

    /// <summary>"10km", "5min", "3rd": numbers with a unit, not the start of a name.</summary>
    [GeneratedRegex(@"^\d+(k|km|m|mn|min|mins|s|sec|secs|h|hr|au|ly|st|nd|rd|th|x|b|bil|mil|j|jumps?)$", RegexOptions.IgnoreCase)]
    private static partial Regex Quantity();

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9 '\-]*[A-Za-z0-9'.\-]$")]
    private static partial Regex PilotName();

    [GeneratedRegex(@"[,;，；。]|\.\s")]
    private static partial Regex Clause();
}

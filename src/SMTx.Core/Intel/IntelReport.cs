using System.Collections.Immutable;
using SMTx.Core.Maps;

namespace SMTx.Core.Intel;

/// <summary>What one player said about one place, in one or more messages.</summary>
/// <param name="Id">Stays the same when a later message adds to the report.</param>
/// <param name="Messages">Never empty. The newest is last.</param>
/// <param name="IsOld">From before SMTx was started. It is shown, but does not alert.</param>
public sealed record IntelReport(long Id, string Channel, ImmutableArray<IntelMessage> Messages, bool IsOld)
{
    public IntelMessage Latest => Messages[^1];

    public string Sender => Messages[0].Sender;

    public DateTimeOffset Time => Latest.Time;

    /// <summary>The systems it is about. Gates only count if no system is named.</summary>
    public ImmutableArray<IntelPart> Places { get; } = FindPlaces(Messages);

    /// <summary>Only asks. It is shown, but does not mark a system.</summary>
    public bool IsQuestion => Messages.All(message => message.IsQuestion);

    /// <summary>Says that nobody is there, about every system it names.</summary>
    public bool IsClear { get; } = AllClear(Messages);

    /// <summary>How many hostiles it speaks of, as far as it says. Null if it does not.</summary>
    public int? Hostiles { get; } = Count(Messages);

    public bool HasNoVisual => Messages.Any(message => message.Has(IntelPartKind.NoVisual));

    private static ImmutableArray<IntelPart> FindPlaces(ImmutableArray<IntelMessage> messages)
    {
        // A later "clear" without a system is about the systems named before.
        bool cleared = IsClearAlone(messages[^1]);
        var parts = messages.SelectMany(message => message.Parts).ToList();
        var named = parts.Where(part => part.Kind == IntelPartKind.System).ToList();
        return
        [
            .. (named.Count > 0 ? named : parts.Where(part => part.Kind == IntelPartKind.Gate))
                .Where(part => part.System is not null).GroupBy(part => part.System).Select(same => same.Last())
                .Select(part => cleared ? part with { IsClear = true } : part),
        ];
    }

    private static bool IsClearAlone(IntelMessage message) => message.Has(IntelPartKind.Clear) && !message.Has(IntelPartKind.System) && !message.IsQuestion;

    private static bool AllClear(ImmutableArray<IntelMessage> messages)
    {
        var places = FindPlaces(messages);
        return places.Length > 0 ? places.All(place => place.IsClear) : IsClearAlone(messages[^1]);
    }

    private static int? Count(ImmutableArray<IntelMessage> messages)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int stated = 0, more = 0, ships = 0;
        foreach (var message in messages)
        {
            int kinds = 0;
            foreach (var part in message.Parts)
            {
                switch (part.Kind)
                {
                    case IntelPartKind.Pilot: names.Add(message.TextOf(part)); break;
                    case IntelPartKind.Ship: kinds++; break;
                    case IntelPartKind.Count when part.IsMore: more = Math.Max(more, part.Count); break;
                    case IntelPartKind.Count: stated = Math.Max(stated, part.Count); break;
                }
            }

            ships = Math.Max(ships, kinds);
        }

        int least = Math.Max(Math.Max(stated, ships), names.Count) + more;
        return least > 0 ? least : null;
    }
}

/// <summary>What is known about one system: the newest word on it.</summary>
/// <param name="Time">When it was last mentioned.</param>
/// <param name="IsClear">Somebody said that nobody is there, after anything else that was said.</param>
/// <param name="Hostiles">Null if nobody said how many.</param>
/// <param name="IsGuess">The system was only named in short.</param>
public sealed record SystemIntel(SystemId System, DateTimeOffset Time, bool IsClear, int? Hostiles, bool IsGuess, long Report);

/// <summary>Everything the intel channels said in the last hour. Never changes once made.</summary>
/// <param name="Reports">The newest is last.</param>
public sealed record IntelState(ImmutableArray<IntelReport> Reports)
{
    public static IntelState Empty { get; } = new([]);

    /// <summary>The newest word on each system. Something clear replaces what was reported before it.</summary>
    public ImmutableArray<SystemIntel> Systems { get; } = Summarise(Reports);

    /// <summary>What was known at an earlier moment.</summary>
    public IntelState At(DateTimeOffset moment) => new(
    [
        .. Reports.Select(report => (Report: report, Messages: report.Messages.RemoveAll(message => message.Time > moment))).Where(report => !report.Messages.IsEmpty)
            .Select(report => new IntelReport(report.Report.Id, report.Report.Channel, report.Messages, report.Report.IsOld)),
    ]);

    private static ImmutableArray<SystemIntel> Summarise(ImmutableArray<IntelReport> reports)
    {
        var newest = new Dictionary<SystemId, SystemIntel>();
        foreach (var report in reports.Where(report => !report.IsQuestion).OrderBy(report => report.Time))
        {
            foreach (var place in report.Places)
            {
                newest[place.System!.Value] = new SystemIntel(place.System.Value, report.Time, place.IsClear, place.IsClear ? null : report.Hostiles, place.IsGuess, report.Id);
            }
        }

        return [.. newest.Values];
    }
}

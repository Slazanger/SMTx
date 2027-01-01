using System.Collections.Immutable;
using SMTx.Core.ClientLogs;
using SMTx.Core.Maps;

namespace SMTx.Core.Intel;

/// <summary>
/// Turns chat lines into reports and keeps those of the last hour. Several clients log the same line, and a player often needs several
/// messages for one report. Not thread-safe, but the states it returns are.
/// </summary>
public sealed class IntelLog(IntelParser parser)
{
    public static readonly TimeSpan RetentionPeriod = TimeSpan.FromHours(1);

    /// <summary>The same text from the same player within this time counts as one message, even in another channel.</summary>
    private static readonly TimeSpan Repeat = TimeSpan.FromSeconds(5);

    /// <summary>Anything a player adds to their report within this time belongs to it.</summary>
    private static readonly TimeSpan FollowUp = TimeSpan.FromSeconds(60);

    private long _lastId;

    public IntelState State { get; private set; } = IntelState.Empty;

    /// <summary>Adds a line. Returns the report that it started or was added to. Null if the line was ignored.</summary>
    public IntelReport? Add(ChatLine line, IntelFilters filters, Func<IReadOnlySet<SystemId>, SystemId?>? nearest = null)
    {
        if (line.Text.Length == 0 || filters.Ignores(line.Sender, line.Text) || IsRepeated(line))
        {
            return null;
        }

        var message = parser.Parse(line.Sender, line.Text, line.Time, filters, nearest);
        var reports = State.Reports;
        int at = FindEarlier(line, message);
        IntelReport report;
        if (at >= 0)
        {
            // Not "with": that would keep what the report worked out from fewer messages.
            report = new IntelReport(reports[at].Id, line.Channel, reports[at].Messages.Add(message), line.IsOld);
            reports = reports.RemoveAt(at).Add(report);
        }
        else
        {
            report = new IntelReport(++_lastId, line.Channel, [message], line.IsOld);
            reports = reports.Add(report);
        }

        State = new IntelState(reports);
        return report;
    }

    /// <summary>Removes reports older than an hour. Returns true if there were any.</summary>
    public bool Forget(DateTimeOffset now)
    {
        if (!State.Reports.Any(report => now - report.Time > RetentionPeriod))
        {
            return false;
        }

        State = new IntelState([.. State.Reports.Where(report => now - report.Time <= RetentionPeriod)]);
        return true;
    }

    public void Clear() => State = IntelState.Empty;

    private bool IsRepeated(ChatLine line)
    {
        foreach (var report in State.Reports)
        {
            if (report.Sender == line.Sender && report.Messages.Any(m => m.Text == line.Text && (m.Time - line.Time).Duration() < Repeat))
            {
                return true;
            }
        }

        return false;
    }

    private int FindEarlier(ChatLine line, IntelMessage message)
    {
        if (message.IsQuestion)
        {
            return -1;
        }

        for (int i = State.Reports.Length - 1; i >= 0; i--)
        {
            var report = State.Reports[i];
            if (report.Sender != line.Sender || report.Channel != line.Channel)
            {
                continue;
            }

            if ((line.Time - report.Time).Duration() > FollowUp || report.IsQuestion)
            {
                return -1;
            }

            // "Jita clear", then "3 sabres": they are somewhere else, or the system is no longer clear. Either way it is news.
            if (report.IsClear && message.HasFacts && !message.Has(IntelPartKind.Clear))
            {
                return -1;
            }

            // "3 sabres", then "nv": more about the same location. Another system means another report, unless the first message named no location.
            bool names = message.Has(IntelPartKind.System);
            bool adds = message.HasFacts || message.Has(IntelPartKind.Clear) || message.Has(IntelPartKind.Gate);
            bool belongs = names ? report.Places.Length == 0 && report.Latest.HasFacts : adds && report.Places.Length > 0;
            return belongs ? i : -1;
        }

        return -1;
    }
}

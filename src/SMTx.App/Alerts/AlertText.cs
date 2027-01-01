using SMTx.App.Resources;
using SMTx.Core.Alerts;
using SMTx.Core.Kills;
using SMTx.Core.Maps;

namespace SMTx.App.Alerts;

/// <summary>The wording of an alert, in the player's language.</summary>
/// <param name="Title">The most important thing: where, or who.</param>
/// <param name="Text">The message or log line itself.</param>
/// <param name="Speech">The text to read out. Short, because the player is busy.</param>
public sealed record AlertText(string Title, string Text, string Speech)
{
    public static AlertText Of(Alert alert, Func<SystemId, string> nameOf, Func<Kill, string> shipOf)
    {
        string? place = alert.System is { } system ? nameOf(system) : null;
        string distance = alert.Jumps is { } jumps ? Strings.Format(Strings.AlertJumps, jumps, alert.Character) : "";
        if (alert.Kill is { } kill)
        {
            string lost = Strings.Format(Strings.AlertKill, place);
            string where = distance.Length > 0 ? $"{lost}, {distance}" : lost;
            return new AlertText(where, Strings.Format(Strings.AlertKillText, shipOf(kill), kill.Attackers), where);
        }

        if (alert.Report is { } report)
        {
            string what = place is null ? Strings.AlertReportUnknown : Strings.Format(report.Hostiles is null ? Strings.AlertReport : Strings.AlertReportCount, place, report.Hostiles);
            string title = distance.Length > 0 ? $"{what}, {distance}" : what;
            return new AlertText(title, $"{report.Sender}: {report.Latest.Text}", title);
        }

        string happened = Strings.Format(alert.Trigger == AlertTrigger.UnderAttack ? Strings.AlertUnderAttack : Strings.AlertDecloaked, alert.Character);
        string text = alert.Line?.Text ?? "";
        return new AlertText(place is null ? happened : $"{happened} ({place})", text, happened);
    }
}

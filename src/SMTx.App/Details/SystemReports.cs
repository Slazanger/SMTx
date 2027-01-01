using SMTx.App.Intel;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;

namespace SMTx.App.Details;

/// <summary>What was said about the system in the last hour.</summary>
public sealed class SystemReports(MapWorkspace maps, LiveData live, Navigation navigation) : DetailsPart(maps, navigation)
{
    /// <summary>The newest first.</summary>
    public IReadOnlyList<Fact> All => System is not { Id: var id } ? [] : Keep(
        live.Intel.Reports.Where(report => report.Places.Any(place => place.System == id)).Reverse()
            .Select(report => new Fact($"{report.Time.ToLocalTime().ToString("t", Strings.Culture)} · {IntelViewModel.StateOf(report)}", string.Join("\n", report.Messages.Select(message => message.Text)))));

    public bool HasAny => All.Count > 0;
}

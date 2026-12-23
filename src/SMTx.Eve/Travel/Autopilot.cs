using System.Collections.Immutable;
using System.Globalization;
using SMTx.Eve.Esi;

namespace SMTx.Eve.Travel;

/// <summary>Sets where a character's autopilot goes. The only thing in this app that changes something in the game.</summary>
public sealed class Autopilot(EsiClient esi, TimeProvider time)
{
    // EVE's client drops waypoints that come too fast.
    private static readonly TimeSpan Between = TimeSpan.FromMilliseconds(200);

    /// <summary>Replaces the route in the game, or adds to its end. The IDs are of systems, stations or structures, in order.</summary>
    /// <param name="clear">The first one replaces everything that was there.</param>
    public async Task SetAsync(EsiSession session, ImmutableArray<long> places, bool clear, CancellationToken cancel)
    {
        for (int i = 0; i < places.Length; i++)
        {
            if (i > 0)
            {
                await Task.Delay(Between, time, cancel).ConfigureAwait(false);
            }

            await esi.PostAsync(string.Create(CultureInfo.InvariantCulture,
                $"/ui/autopilot/waypoint?add_to_beginning=false&clear_other_waypoints={(clear && i == 0 ? "true" : "false")}&destination_id={places[i]}"), session, cancel).ConfigureAwait(false);
        }
    }
}

using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Globalization;
using System.Net;
using System.Text.Json;
using SMTx.Core.Characters;
using SMTx.Core.Scans;
using SMTx.Core.Ships;
using SMTx.Eve.Web;

namespace SMTx.Eve.Pilots;

/// <summary>What zKillboard said about a pilot, and when.</summary>
public sealed record KnownPilot(DateTimeOffset Time, PilotRecord Record);

/// <summary>
/// What zKillboard knows of single pilots. Only for when the player asks: each pilot is a request. They go out one after another with a pause between, because
/// zKillboard is one person's free service. Its address for statistics is documented, but not every field in the answer, so nothing here relies on one being there.
/// </summary>
public sealed class PilotRecords(WebSender web, TimeProvider time)
{
    /// <summary>Between two requests.</summary>
    public static readonly TimeSpan Pause = TimeSpan.FromSeconds(1.5);

    /// <summary>zKillboard makes these numbers anew every ten minutes at most. How somebody fights holds much longer.</summary>
    public static readonly TimeSpan KeptFor = TimeSpan.FromDays(7);

    // Groups of ships: Force Recon Ship, Stealth Bomber and Black Ops. And the type of the Monitor.
    private static readonly int[] CynoShips = [833, 834, 898];
    private const int Monitor = 45534, MostShips = 5, DaysOfWeek = 7;

    private readonly ConcurrentDictionary<CharacterId, KnownPilot> _known = [];

    /// <summary>Everything that still holds, to keep over a restart.</summary>
    public IReadOnlyDictionary<CharacterId, KnownPilot> Known => _known.Where(pilot => Holds(pilot.Value)).ToDictionary();

    /// <summary>What was asked for already and still holds, or null.</summary>
    public PilotRecord? Find(CharacterId pilot) => _known.TryGetValue(pilot, out var known) && Holds(known) ? known.Record : null;

    public void Remember(CharacterId pilot, KnownPilot known) => _known[pilot] = known;

    /// <summary>Asks for one pilot after another, and leaves out those it knows.</summary>
    /// <param name="found">Told after each, on any thread.</param>
    /// <exception cref="SourceException">zKillboard did not answer, or wants fewer requests. What was found so far is kept.</exception>
    public async Task LoadAsync(IEnumerable<CharacterId> pilots, Action found, CancellationToken cancel)
    {
        bool isFirst = true;
        foreach (var pilot in pilots.Where(pilot => Find(pilot) is null))
        {
            if (!isFirst)
            {
                await Task.Delay(Pause, time, cancel).ConfigureAwait(false);
            }

            isFirst = false;
            using var request = new HttpRequestMessage(HttpMethod.Get, $"https://zkillboard.com/api/stats/characterID/{pilot}/kills/");
            var answer = await web.SendAsync(request, cancel).ConfigureAwait(false);
            if (answer.Status != HttpStatusCode.OK)
            {
                throw new SourceException($"zkillboard.com: {(int)answer.Status} {answer.Status}", answer.Status, answer.RetryAfter(time.GetUtcNow()), isPause: answer.Status == HttpStatusCode.TooManyRequests);
            }

            _known[pilot] = new(time.GetUtcNow(), Read(answer.Body));
            found();
        }
    }

    internal static PilotRecord Read(byte[] body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var all = document.RootElement;
            if (Part(all, "error") is { ValueKind: JsonValueKind.String } error)
            {
                throw new SourceException($"zkillboard.com: {error.GetString()}");
            }

            return new(Number(all, "shipsDestroyed"), Number(all, "shipsLost"), Number(all, "soloKills"), Part(all, "iskDestroyed") is { ValueKind: JsonValueKind.Number } isk ? isk.GetDouble() : 0,
                Number(all, "gangRatio"), Number(all, "soloRatio"), ShipsOf(all), CynoShips.Sum(group => LostOf(all, group)), FliesMonitor(all), HoursOf(all));
        }
        catch (JsonException error)
        {
            throw new SourceException($"zkillboard.com: the pilot cannot be read. {error.Message}", inner: error);
        }
    }

    private bool Holds(KnownPilot known) => time.GetUtcNow() - known.Time < KeptFor;

    /// <summary>The ships of the last weeks if there are any, or else those of all time.</summary>
    private static ImmutableArray<UsualShip> ShipsOf(JsonElement all)
    {
        var recent = Ships(RecentShips(all), "appearances");
        return recent.IsEmpty ? Ships(AllShips(all), "kills") : recent;

        static ImmutableArray<UsualShip> Ships(IEnumerable<JsonElement> list, string count) =>
        [
            .. list.Select(ship => new UsualShip(new(Number(ship, "shipTypeID")), Number(ship, count))).Where(ship => ship.Ship.Value > 0 && ship.Uses > 0 && !ShipKinds.IsPod(ship.Ship))
                .OrderByDescending(ship => ship.Uses).Take(MostShips),
        ];
    }

    private static bool FliesMonitor(JsonElement all) => RecentShips(all).Concat(AllShips(all)).Any(ship => Number(ship, "shipTypeID") == Monitor);

    private static IEnumerable<JsonElement> RecentShips(JsonElement all) => Items(Part(all, "topShips"));

    private static IEnumerable<JsonElement> AllShips(JsonElement all) =>
        Items(Items(Part(all, "topAllTime")).Where(list => Part(list, "type") is { ValueKind: JsonValueKind.String } type && type.GetString() == "ship").Select(list => Part(list, "data")).FirstOrDefault());

    private static int LostOf(JsonElement all, int group) => Part(Part(all, "groups"), Text(group)) is { } found ? Number(found, "shipsLost") : 0;

    /// <summary>There is a list of hours for each day of the week. Hours without a kill are left out.</summary>
    private static ImmutableArray<int> HoursOf(JsonElement all)
    {
        var days = Enumerable.Range(0, DaysOfWeek).Select(day => Part(Part(all, "activity"), Text(day))).OfType<JsonElement>().ToList();
        return days.Count == 0 ? [] : [.. Enumerable.Range(0, PilotRecord.HoursOfDay).Select(hour => days.Sum(day => Number(day, Text(hour))))];
    }

    private static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);

    // An empty list stands for "nothing" where there is an object otherwise.
    private static JsonElement? Part(JsonElement? of, string name) => of is { ValueKind: JsonValueKind.Object } all && all.TryGetProperty(name, out var part) ? part : null;

    private static IEnumerable<JsonElement> Items(JsonElement? of) => of is { ValueKind: JsonValueKind.Array } list ? list.EnumerateArray() : [];

    private static int Number(JsonElement of, string name) => Part(of, name) is { ValueKind: JsonValueKind.Number } number && number.GetDouble() is var value && Math.Abs(value) < int.MaxValue ? (int)Math.Round(value) : 0;
}

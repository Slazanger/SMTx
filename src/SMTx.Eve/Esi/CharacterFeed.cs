using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using SMTx.Core.Characters;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Eve.SignIn;
using SMTx.Eve.Travel;
using SMTx.Eve.Web;

namespace SMTx.Eve.Esi;

public sealed record CharacterPlace(SystemId System);

public sealed record CharacterPresence(bool IsOnline);

/// <summary>ESI's data about one signed-in character.</summary>
public sealed class CharacterFeed : IDisposable
{
    private static readonly TimeSpan BetweenPresence = TimeSpan.FromMinutes(1), OnTheMove = TimeSpan.FromSeconds(5), WithLogs = TimeSpan.FromSeconds(30), WhileOffline = TimeSpan.FromMinutes(10),
        BetweenStandings = TimeSpan.FromMinutes(10), BetweenFleets = TimeSpan.FromMinutes(1), BetweenMembers = TimeSpan.FromSeconds(10),
        BetweenClones = TimeSpan.FromMinutes(2), StructureHolds = TimeSpan.FromHours(1);

    private readonly EsiClient _esi;
    private readonly TimeProvider _time;
    private readonly Func<bool> _hasLogs;

    // Only used by the poll for clones, which never runs twice at once.
    private readonly Dictionary<long, (ClonePlace Place, DateTimeOffset Until)> _structures = [];

    /// <param name="hasLogs">Whether the logs already show this character's location. If so, ESI is asked less often. Called from any thread.</param>
    public CharacterFeed(EsiClient esi, EsiSession session, TimeProvider time, Func<bool> hasLogs)
    {
        (_esi, Session, _time, _hasLogs) = (esi, session, time, hasLogs);
        Location = new(LoadLocationAsync, time, TimeSpan.FromHours(1));
        Presence = new(LoadPresenceAsync, time, TimeSpan.FromHours(24));
        Standings = new(LoadStandingsAsync, time, TimeSpan.FromHours(6));
        Fleet = new(LoadFleetAsync, time, TimeSpan.FromMinutes(1));
        Clones = new(LoadClonesAsync, time, TimeSpan.FromHours(1));
        Presence.Changed += () =>
        {
            // A character who has just logged in may be anywhere.
            if (Presence.Value is { IsOnline: true } && !_wasOnline)
            {
                Location.Ask();
            }

            _wasOnline = Presence.Value is { IsOnline: true };
        };
    }

    private volatile bool _wasOnline;

    public EsiSession Session { get; }

    public Poll<CharacterPlace> Location { get; }

    public Poll<CharacterPresence> Presence { get; }

    public Poll<Standings> Standings { get; }

    /// <summary>Needs <see cref="Scopes.Fleet"/>.</summary>
    public Poll<Fleet> Fleet { get; }

    /// <summary>Needs <see cref="Scopes.Clones"/>.</summary>
    public Poll<CloneState> Clones { get; }

    public void Dispose()
    {
        Clones.Dispose();
        Fleet.Dispose();
        Location.Dispose();
        Presence.Dispose();
        Standings.Dispose();
        _esi.Forget(Session);
        Session.Dispose();
    }

    private string Path => $"/characters/{Session.Character}";

    private async Task<Loaded<CharacterPlace>> LoadLocationAsync(CancellationToken cancel)
    {
        var answer = await _esi.GetAsync($"{Path}/location", EsiJson.Default.LocationRecord, cancel, Session).ConfigureAwait(false);
        var wait = Presence.Value is not { IsOnline: true } ? WhileOffline : _hasLogs() ? WithLogs : OnTheMove;
        return new(new CharacterPlace(new(answer.Value.SolarSystemId)), answer.Time, Later(answer.Expires, _time.GetUtcNow() + wait));
    }

    private async Task<Loaded<CharacterPresence>> LoadPresenceAsync(CancellationToken cancel)
    {
        var answer = await _esi.GetAsync($"{Path}/online", EsiJson.Default.OnlineRecord, cancel, Session).ConfigureAwait(false);
        // Counts from now. ESI may report the time of the last change, and an hour later the character would seem to be gone.
        return new(new CharacterPresence(answer.Value.Online), _time.GetUtcNow(), Later(answer.Expires, _time.GetUtcNow() + BetweenPresence));
    }

    private async Task<Loaded<Fleet>> LoadFleetAsync(CancellationToken cancel)
    {
        var fleet = await FindAsync($"{Path}/fleet", EsiJson.Default.FleetRecord).ConfigureAwait(false);
        if (fleet is null)
        {
            return Make(new(FleetState.None, []), BetweenFleets);
        }

        // Only the fleet boss may ask for the members, and the boss may have changed a moment ago.
        var members = fleet.FleetBossId != Session.Character.Value ? null
            : await FindAsync($"/fleets/{fleet.FleetId.ToString(CultureInfo.InvariantCulture)}/members", EsiJson.Default.FleetMemberRecordArray).ConfigureAwait(false);
        return members is null ? Make(new(FleetState.NotBoss, []), BetweenFleets)
            : Make(new(FleetState.Boss, [.. members.Select(member => new FleetMember(new(member.CharacterId), new(member.SolarSystemId), new(member.ShipTypeId)))]), BetweenMembers);

        async Task<T?> FindAsync<T>(string path, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
            where T : class
        {
            try
            {
                return (await _esi.GetAsync(path, type, cancel, Session).ConfigureAwait(false)).Value;
            }
            catch (SourceException error) when (error.Status == HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        Loaded<Fleet> Make(Fleet found, TimeSpan wait) => new(found, _time.GetUtcNow(), _time.GetUtcNow() + wait);
    }

    private async Task<Loaded<CloneState>> LoadClonesAsync(CancellationToken cancel)
    {
        var clones = await _esi.GetAsync($"{Path}/clones", EsiJson.Default.ClonesRecord, cancel, Session).ConfigureAwait(false);
        var implants = await _esi.GetAsync($"{Path}/implants", EsiJson.Default.Int32Array, cancel, Session).ConfigureAwait(false);
        var home = clones.Value.HomeLocation is { LocationId: > 0 } place ? await PlaceAsync(place.LocationId, place.LocationType, cancel).ConfigureAwait(false) : null;
        var jumps = ImmutableArray.CreateBuilder<JumpClone>();
        foreach (var clone in clones.Value.JumpClones)
        {
            var where = await PlaceAsync(clone.LocationId, clone.LocationType, cancel).ConfigureAwait(false);
            jumps.Add(new(clone.JumpCloneId, string.IsNullOrWhiteSpace(clone.Name) ? null : clone.Name.Trim(), where, Ids(clone.Implants)));
        }

        var now = _time.GetUtcNow();
        return new(new CloneState(Ids(implants.Value), home, jumps.ToImmutable(), clones.Value.LastCloneJumpDate), now, Later(Later(clones.Expires, implants.Expires), now + BetweenClones));

        static ImmutableArray<ImplantId> Ids(int[] ids) => [.. ids.Select(id => new ImplantId(id))];
    }

    private async Task<ClonePlace> PlaceAsync(long id, string? type, CancellationToken cancel)
    {
        if (type != "structure")
        {
            return new(id, IsStructure: false);
        }

        if (_structures.TryGetValue(id, out var known) && _time.GetUtcNow() < known.Until)
        {
            return known.Place;
        }

        var place = new ClonePlace(id, IsStructure: true);
        if (Session.Allowed?.Contains(Scopes.ReadStructures) != true)
        {
            return place;
        }

        try
        {
            var structure = (await _esi.GetAsync($"/universe/structures/{id.ToString(CultureInfo.InvariantCulture)}", TravelJson.Default.StructureRecord, cancel, Session).ConfigureAwait(false)).Value;
            place = place with { Name = structure.Name, System = new(structure.SolarSystemId) };
        }
        catch (SourceException error) when (error.Status is HttpStatusCode.Forbidden or HttpStatusCode.NotFound)
        {
            // The character may no longer be able to dock there, or the structure is gone. ESI counts such refusals, so do not ask again soon.
        }
        catch (SourceException error)
        {
            // The clones are worth showing without the name, or with the previous one. The next poll asks again.
            Trace.TraceWarning(error.Message);
            return known.Place ?? place;
        }

        _structures[id] = (place, _time.GetUtcNow() + StructureHolds);
        return place;
    }

    private async Task<Loaded<Standings>> LoadStandingsAsync(CancellationToken cancel)
    {
        var found = await _esi.PostAsync("/characters/affiliation", [Session.Character.Value], EsiJson.Default.Int64Array, EsiJson.Default.AffiliationRecordArray, cancel).ConfigureAwait(false);
        if (found is not [var own, ..])
        {
            throw new SourceException("ESI /characters/affiliation: the list is empty.");
        }

        var personal = await ContactsAsync(Path, Scopes.Contacts, cancel).ConfigureAwait(false);
        var corporation = await ContactsAsync($"/corporations/{own.CorporationId.ToString(CultureInfo.InvariantCulture)}", Scopes.CorporationContacts, cancel).ConfigureAwait(false);
        var alliance = own.AllianceId is { } id ? await ContactsAsync($"/alliances/{id.ToString(CultureInfo.InvariantCulture)}", Scopes.AllianceContacts, cancel).ConfigureAwait(false) : [];
        var now = _time.GetUtcNow();
        return new(new Standings(new Affiliation(new(own.CorporationId), own.AllianceId is { } a ? new(a) : null), personal, corporation, alliance), now, now + BetweenStandings);
    }

    private async Task<List<Contact>> ContactsAsync(string owner, string scope, CancellationToken cancel)
    {
        var contacts = new List<Contact>();
        try
        {
            for (int page = 1, pages = 1; page <= pages; page++)
            {
                if (Session.Allowed?.Contains(scope) == false)
                {
                    break;
                }

                var answer = await _esi.GetAsync($"{owner}/contacts{(page > 1 ? $"?page={page}" : "")}", EsiJson.Default.ContactRecordArray, cancel, Session).ConfigureAwait(false);
                pages = answer.Pages;
                contacts.AddRange(answer.Value.Select(contact => new Contact(contact.ContactId, contact.Standing)));
            }
        }
        catch (SourceException error) when (error.Status == HttpStatusCode.Forbidden)
        {
            // The character changed corporation a moment ago, or did not give permission. The other lists still count.
            Trace.TraceWarning(error.Message);
        }

        return contacts;
    }

    private static DateTimeOffset Later(DateTimeOffset a, DateTimeOffset b) => a > b ? a : b;
}

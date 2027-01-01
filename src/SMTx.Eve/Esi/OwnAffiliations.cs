using System.Collections.Frozen;
using System.Net;
using SMTx.Core.Characters;
using SMTx.Core.Organisations;
using SMTx.Eve.Web;

namespace SMTx.Eve.Esi;

public sealed record AffiliationList(FrozenDictionary<CharacterId, Affiliation> Characters);

/// <summary>
/// The corporation and alliance of the player's own characters. This information is public in ESI, so nobody has to be signed in. Thread-safe.
/// </summary>
public sealed class OwnAffiliations : IDisposable
{
    // ESI caches the answer for this long.
    private static readonly TimeSpan Between = TimeSpan.FromHours(1);

    private readonly EsiClient _esi;
    private readonly TimeProvider _time;
    private readonly Lock _lock = new();
    private readonly HashSet<CharacterId> _characters = [], _unknown = [];

    public OwnAffiliations(EsiClient esi, TimeProvider time)
    {
        (_esi, _time) = (esi, time);
        Poll = new(LoadAsync, time, TimeSpan.FromHours(24));

        // Characters may have been added while the last request was in progress.
        Poll.Changed += AskForMissing;
    }

    public Poll<AffiliationList> Poll { get; }

    public void Want(bool wanted)
    {
        Poll.Want(wanted);
        AskForMissing();
    }

    /// <summary>Sets the player's characters. New ones are requested at once.</summary>
    public void Know(IEnumerable<CharacterId> characters)
    {
        lock (_lock)
        {
            int before = _characters.Count;
            _characters.UnionWith(characters);
            if (_characters.Count == before)
            {
                return;
            }
        }

        AskForMissing();
    }

    public void Dispose() => Poll.Dispose();

    private void AskForMissing()
    {
        bool isMissing;
        lock (_lock)
        {
            isMissing = _characters.Any(character => !_unknown.Contains(character) && Poll.Value?.Characters.ContainsKey(character) != true);
        }

        if (isMissing)
        {
            Poll.Ask();
        }
    }

    private async Task<Loaded<AffiliationList>> LoadAsync(CancellationToken cancel)
    {
        long[] ids;
        lock (_lock)
        {
            ids = [.. _characters.Except(_unknown).Select(character => character.Value).Order()];
        }

        var found = await FindAsync(ids, cancel).ConfigureAwait(false);
        var now = _time.GetUtcNow();
        return new(new AffiliationList(found.ToFrozenDictionary()), now, now + Between);
    }

    private async Task<Dictionary<CharacterId, Affiliation>> FindAsync(long[] ids, CancellationToken cancel)
    {
        var found = new Dictionary<CharacterId, Affiliation>();
        if (ids.Length == 0)
        {
            return found;
        }

        try
        {
            foreach (var record in await _esi.PostAsync("/characters/affiliation", ids, EsiJson.Default.Int64Array, EsiJson.Default.AffiliationRecordArray, cancel).ConfigureAwait(false))
            {
                found[new(record.CharacterId)] = new(new(record.CorporationId), record.AllianceId is > 0 and { } alliance ? new(alliance) : null);
            }

            Forget(ids.Where(id => !found.ContainsKey(new(id))));
        }
        catch (SourceException error) when (error.Status is HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
        {
            // ESI rejects the whole batch if one ID is wrong, such as a deleted character whose logs are still there. Smaller and smaller batches find that ID.
            if (ids.Length == 1)
            {
                Forget(ids);
                return found;
            }

            foreach (long[] half in ids.Chunk((ids.Length + 1) / 2))
            {
                foreach (var (character, affiliation) in await FindAsync(half, cancel).ConfigureAwait(false))
                {
                    found[character] = affiliation;
                }
            }
        }

        return found;
    }

    private void Forget(IEnumerable<long> ids)
    {
        lock (_lock)
        {
            _unknown.UnionWith(ids.Select(id => new CharacterId(id)));
        }
    }
}

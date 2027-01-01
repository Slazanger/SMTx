using System.Collections.Frozen;
using System.Collections.Immutable;
using SkiaSharp;
using SMTx.App.Settings;
using SMTx.App.World;
using SMTx.Core.Characters;
using SMTx.Core.Factions;
using SMTx.Core.Kills;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Core.Routes;
using SMTx.Core.Ships;
using SMTx.Core.Sources;
using SMTx.Core.Sovereignty;
using SMTx.Core.Universe;
using SMTx.Eve.Esi;
using SMTx.Eve.EveScout;
using SMTx.Eve.Images;
using SMTx.Eve.Insurgencies;
using SMTx.Eve.Web;
using SMTx.Eve.ZKillboard;
using SMTx.Map;

namespace SMTx.App.Live;

/// <summary>The kinds of data about New Eden that the app gets from the internet. Each is requested only while something uses it.</summary>
[Flags]
public enum WorldParts
{
    None = 0,
    Server = 1,
    Activity = 2,
    Sovereignty = 4,
    Campaigns = 8,
    War = 16,
    Incursions = 32,
    Insurgencies = 64,

    /// <summary>From zKillboard. The setting decides whether they are read, not whether anything uses them.</summary>
    Kills = 128,

    /// <summary>Names of alliances, corporations and characters. Requested one by one as needed.</summary>
    Names = 256,

    /// <summary>The active character's standings towards others. Requested by the sign-in service, not from here.</summary>
    Standings = 512,

    /// <summary>Wormholes to Thera and Turnur, from EVE-Scout.</summary>
    Wormholes = 1024,

    /// <summary>Metaliminal storms, from EVE-Scout.</summary>
    Storms = 2048,

    /// <summary>Upgrades of sovereignty hubs, provided by the player. Always available.</summary>
    Hubs = 4096,

    /// <summary>The members of the fleet. Requested by the sign-in service, not from here.</summary>
    Fleet = 8192,

    /// <summary>The corporations and alliances of the player's own characters.</summary>
    Affiliations = 16384,

    /// <summary>The clones and implants of the player's own characters. Requested by the sign-in service, not from here.</summary>
    Clones = 32768,
    All = 65535,
}

/// <summary>The data sources on the internet, in the order shown to the player. Each works or fails independently.</summary>
public enum WorldSource
{
    Esi,
    Kills,
    Insurgencies,
    Wormholes,
    Storms,
}

/// <summary>
/// All internet data that is shared by every character. It outlives the shell. Use it on the UI thread; requests run on other threads, and each source can fail
/// without affecting the others.
/// </summary>
public sealed class WorldData : IDisposable
{
    private static readonly TimeSpan BetweenSaves = TimeSpan.FromMinutes(5), CheckInterval = TimeSpan.FromSeconds(10);

    private readonly SettingsService _settings;
    private readonly TimeProvider _time;
    private readonly Action<Action> _onUiThread;
    private readonly WorldCacheFile _cache;
    private readonly KillLog _kills = new();
    private readonly NpcKillHistory _npcKills = new();
    private readonly Dictionary<WorldParts, int> _uses = [];

    // Empty without internet access.
    private readonly List<Asked> _asked = [];
    private readonly List<IDisposable> _owned = [];
    private readonly PublicData? _public;
    private readonly Poll<InsurgencyList>? _insurgencies;
    private readonly Poll<WormholeList>? _wormholes;
    private readonly Poll<StormList>? _storms;
    private readonly KillFeed? _feed;
    private readonly NameService? _names;
    private readonly OwnAffiliations? _affiliations;
    private readonly PictureSource? _pictures;
    private readonly OwnerColours _colours;
    private readonly ITimer _timer;
    private DateTimeOffset _saved;
    private bool _disposed;

    /// <param name="http">Null for no internet access at all.</param>
    /// <param name="folder">Where to keep the cache. Null to keep nothing.</param>
    /// <param name="onUiThread">Queues an action to run soon on the UI thread.</param>
    public WorldData(MapData map, ShipData ships, ImplantData implants, SettingsService settings, TimeProvider time, Action<Action> onUiThread, HttpMessageInvoker? http, string version, string? folder, bool isWebPage = false)
    {
        (_settings, _time, _onUiThread, _cache, _saved) = (settings, time, onUiThread, new WorldCacheFile(folder), time.GetUtcNow());
        IsWebPage = isWebPage;
        Ships = new ShipKinds(ships);
        Implants = implants;
        Hubs = new HubBook(folder);
        _colours = new OwnerColours(LogoOf, LogoOf, time);
        Hubs.Changed += () => RaiseChanged(WorldParts.Hubs);
        if (http is not null)
        {
            Web = new WebSender(http, version, time);
            Esi = new EsiClient(Web, time);
            _public = Own(new PublicData(Esi, map, time));
            _insurgencies = isWebPage ? null : Own(new InsurgencySource(Web, time).CreatePoll());
            _wormholes = Own(new EveScoutSource(Web, time).CreatePoll());
            _storms = Own(new StormSource(Web, new JumpMap(map), time).CreatePoll());
            _feed = Own(new KillFeed(Web, map, Ships, time));
            _names = Own(new NameService(Esi, time));
            _affiliations = Own(new OwnAffiliations(Esi, time));
            _pictures = Own(new PictureSource(Web, time));
            Remember();

            // A new source needs only a line here, its value below, and its name where the player and the log see it.
            Ask(WorldParts.Server, WorldSource.Esi, _public.Server);
            Ask(WorldParts.Activity, WorldSource.Esi, _public.Activity);
            Ask(WorldParts.Sovereignty, WorldSource.Esi, _public.Sovereignty);
            Ask(WorldParts.Campaigns, WorldSource.Esi, _public.Campaigns);
            Ask(WorldParts.War, WorldSource.Esi, _public.War);
            Ask(WorldParts.Incursions, WorldSource.Esi, _public.Incursions);
            Ask(WorldParts.Affiliations, WorldSource.Esi, _affiliations.Poll, _affiliations.Want);
            Ask(WorldParts.Insurgencies, WorldSource.Insurgencies, _insurgencies);
            Ask(WorldParts.Wormholes, WorldSource.Wormholes, _wormholes);
            Ask(WorldParts.Storms, WorldSource.Storms, _storms);

            // Kills arrive one by one, so there is no value to wait for.
            _asked.Add(new(WorldParts.Kills, WorldSource.Kills, () => _feed.Status, wanted => _feed.Want(wanted && Settings.Kills), () => { }, () => true));
            _feed.StatusChanged += () => _onUiThread(() => StatusChanged?.Invoke());
            _feed.Arrived += kills => _onUiThread(() => Take(kills));
            _names.Changed += () => RaiseChanged(WorldParts.Names);
            _pictures.Changed += () => RaiseChanged(WorldParts.Names);
        }

        settings.Changed += OnSettingsChanged;
        _timer = time.CreateTimer(_ => _onUiThread(Tick), null, CheckInterval, CheckInterval);
    }

    /// <summary>Raised when one or more parts have new data. Also raised when a part becomes unavailable.</summary>
    public event Action<WorldParts>? Changed;

    /// <summary>Raised when a kill that happened a moment ago comes in, for alerts.</summary>
    public event Action<Kill>? Killed;

    /// <summary>Raised when one of the sources starts, stops or fails.</summary>
    public event Action? StatusChanged;

    /// <summary>Raised when the set of parts in use changes.</summary>
    public event Action? UsesChanged;

    public bool HasInternet => _public is not null;

    internal WebSender? Web { get; }

    internal EsiClient? Esi { get; }

    public ShipKinds Ships { get; }

    public ImplantData Implants { get; }

    public DateTimeOffset Now => _time.GetUtcNow();

    /// <summary>Null while the status is unknown, including when the server does not answer.</summary>
    public ServerStatus? Server => _public?.Server is { Status.State: SourceState.Live } server ? server.Value : null;

    public ActivitySnapshot? Activity => _public?.Activity.Value;

    /// <summary>The change in NPC kills within an hour. Null until it is known.</summary>
    public FrozenDictionary<SystemId, int>? NpcChange => _npcKills.Change;

    public SovereigntyMap? Sovereignty => _public?.Sovereignty.Value;

    public CampaignList? Campaigns => _public?.Campaigns.Value;

    public FactionWar? War => _public?.War.Value;

    public IncursionList? Incursions => _public?.Incursions.Value;

    /// <summary>
    /// Whether the app runs in a browser, which only lets a page contact sites that allow it. EVE's website, the source of the insurgencies, and zKillboard's
    /// statistics do not.
    /// </summary>
    public bool IsWebPage { get; }

    public InsurgencyList? Insurgencies => _insurgencies?.Value;

    /// <summary>Wormholes to Thera and Turnur. Some may have closed since.</summary>
    public WormholeList? Wormholes => _wormholes?.Value;

    /// <summary>Metaliminal storms and the systems they affect.</summary>
    public StormList? Storms => _storms?.Value;

    /// <summary>Upgrades installed in sovereignty hubs, as far as the player has provided them.</summary>
    public HubBook Hubs { get; }

    /// <summary>Kills of the last two hours, newest last.</summary>
    public ImmutableArray<Kill> Kills => _kills.All;

    private WorldSettings Settings => _settings.Current.World;

    /// <summary>The name of an alliance, corporation or character. Null while it is unknown.</summary>
    public string? NameOf(long id) => _names?.Find(id);

    public string? NameOf(AllianceId? alliance) => alliance is { } id ? NameOf(id.Value) : null;

    /// <summary>The same, but without requesting the name if it is unknown.</summary>
    public string? KnownNameOf(AllianceId alliance) => _names?.Peek(alliance.Value);

    public string? TickerOf(AllianceId alliance) => _names?.FindTicker(alliance.Value);

    /// <summary>A source's state, which is the worst state among its parts in use. Off without internet access, and where the source cannot be reached.</summary>
    public SourceStatus StatusOf(WorldSource source) => _asked.Where(asked => asked.Source == source).Select(asked => asked.Status()).ToList() switch
    {
        [] => new(SourceState.Off),
        [var only] => only,
        var several => Worst(several),
    };

    /// <summary>Whether any of these parts has been requested from the internet but not answered yet.</summary>
    public bool WaitsFor(WorldParts parts) => _asked.Any(asked => parts.HasFlag(asked.Part) && !asked.HasValue());

    /// <summary>The corporation and alliance of one of the player's characters. Null while unknown.</summary>
    public Affiliation? AffiliationOf(CharacterId character) => _affiliations?.Poll.Value?.Characters.GetValueOrDefault(character);

    /// <summary>Sets the player's characters, for <see cref="AffiliationOf"/>.</summary>
    public void Know(IEnumerable<CharacterId> own) => _affiliations?.Know(own);

    public bool IsUsed(WorldParts part) => _uses.GetValueOrDefault(part) > 0;

    /// <summary>A character's portrait as an image file. Null while there is none.</summary>
    public byte[]? PortraitOf(CharacterId character) => _pictures?.Find(character);

    /// <summary>An alliance's logo as an image file. Null while there is none.</summary>
    public byte[]? LogoOf(AllianceId alliance) => _pictures?.FindLogo(alliance);

    /// <summary>An implant's icon as an image file. Null while there is none.</summary>
    public byte[]? IconOf(ImplantId implant) => _pictures?.FindIcon(implant);

    public byte[]? LogoOf(FactionId faction) => _pictures?.FindLogo(faction);

    /// <summary>An owner's colour throughout the app, taken from its logo except for the four empires. Transparent if there is no owner.</summary>
    public SKColor ColourOf(SystemClaim claim) => claim.Alliance is { } alliance ? _colours.Of(alliance) : claim.Faction is { } faction ? _colours.Of(faction) : SKColors.Transparent;

    /// <summary>Requests some parts until the result is disposed.</summary>
    public IDisposable Use(WorldParts parts)
    {
        Count(parts, 1);
        return new Usage(() => Count(parts, -1));
    }

    /// <summary>Retries failed requests now.</summary>
    public void RetryNow()
    {
        _asked.ForEach(asked => asked.RetryNow());
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _settings.Changed -= OnSettingsChanged;
        _timer.Dispose();
        if (_names is not null)
        {
            _cache.Save(Snapshot());
        }

        _owned.ForEach(owned => owned.Dispose());
    }

    internal static SourceStatus Worst(params IReadOnlyList<SourceStatus> all)
    {
        var used = all.Where(status => status.State != SourceState.Off).ToList();
        if (used.Count == 0)
        {
            return new(SourceState.Off);
        }

        string problems = string.Join('\n', used.Select(status => status.Problem).OfType<string>().Distinct());
        return new(
            used.Any(status => status.State == SourceState.Unavailable) ? SourceState.Unavailable : used.Any(status => status.State == SourceState.Stale) ? SourceState.Stale : SourceState.Live,
            used.Max(status => status.LastNews), problems.Length > 0 ? problems : null);
    }

    private void Count(WorldParts parts, int change)
    {
        foreach (var part in Enum.GetValues<WorldParts>().Where(part => part is not WorldParts.None and not WorldParts.All && parts.HasFlag(part)))
        {
            int uses = _uses[part] = _uses.GetValueOrDefault(part) + change;
            Want(part, uses > 0);
        }

        UsesChanged?.Invoke();
    }

    private void Want(WorldParts part, bool wanted)
    {
        if (_disposed)
        {
            return;
        }

        foreach (var asked in _asked.Where(asked => asked.Part == part))
        {
            asked.Want(wanted);
        }
    }

    private T Own<T>(T made)
        where T : IDisposable
    {
        _owned.Add(made);
        return made;
    }

    /// <param name="poll">Null for a source that cannot be reached here.</param>
    /// <param name="want">Only needed if starting and stopping takes more than the poll does by itself.</param>
    private void Ask(WorldParts part, WorldSource source, IPoll? poll, Action<bool>? want = null)
    {
        _asked.Add(poll is null
            ? new(part, source, () => new(SourceState.Off), _ => { }, () => { }, () => false)
            : new(part, source, () => poll.Status, want ?? poll.Want, poll.RetryNow, () => poll.HasValue));
        poll?.Changed += () => RaiseChanged(part);
    }

    private void RaiseChanged(WorldParts part) => _onUiThread(() =>
    {
        if (_disposed)
        {
            return;
        }

        if (part == WorldParts.Activity && Activity is { } activity)
        {
            _npcKills.Add(new NpcKillSample(activity.Time, activity.Systems.Where(system => system.Value.NpcKills > 0).ToFrozenDictionary(system => system.Key, system => system.Value.NpcKills)));
        }

        Changed?.Invoke(part);
        StatusChanged?.Invoke();
    });

    private void Take(IReadOnlyList<Kill> kills)
    {
        if (_disposed)
        {
            return;
        }

        var added = _kills.Add(kills, Now);
        if (added.Count == 0)
        {
            return;
        }

        Changed?.Invoke(WorldParts.Kills);
        foreach (var kill in added)
        {
            Killed?.Invoke(kill);
        }
    }

    private void Tick()
    {
        if (_disposed)
        {
            return;
        }

        if (_kills.Forget(Now))
        {
            Changed?.Invoke(WorldParts.Kills);
        }

        if (_names is not null && Now - _saved > BetweenSaves)
        {
            _saved = Now;
            var snapshot = Snapshot();
            _ = Task.Run(() => _cache.Save(snapshot));
        }
    }

    private void OnSettingsChanged(AppSettings before)
    {
        if (before.World != Settings)
        {
            Want(WorldParts.Kills, _uses.GetValueOrDefault(WorldParts.Kills) > 0);
            if (!Settings.Kills)
            {
                _kills.Clear();
                _feed?.Forget();
            }

            Changed?.Invoke(WorldParts.Kills);
        }
    }

    private void Remember()
    {
        var cache = _cache.Load();
        _names!.Remember(cache.Names ?? new Dictionary<long, KnownName>());
        _colours.Remember(cache.OwnerColours ?? []);
        foreach (var sample in cache.NpcKills ?? [])
        {
            _npcKills.Add(new NpcKillSample(sample.Time, sample.Kills.ToFrozenDictionary(system => new SystemId(system.Key), system => system.Value)));
        }

        if (cache.Feed is { } position && Settings.Kills)
        {
            _kills.Add(cache.Kills ?? [], Now);
            _feed!.Resume(position);
        }
    }

    private WorldCache Snapshot() => new(
        WorldCache.CurrentVersion, _names!.Known.ToDictionary(), [.. _npcKills.Samples.Select(sample => new SavedNpcKills(sample.Time, sample.Kills.ToDictionary(system => system.Key.Value, system => system.Value)))],
        _feed!.Safe, _kills.All, _colours.Known);

    /// <summary>One part that is requested from the internet.</summary>
    private sealed record Asked(WorldParts Part, WorldSource Source, Func<SourceStatus> Status, Action<bool> Want, Action RetryNow, Func<bool> HasValue);

    private sealed class Usage(Action release) : IDisposable
    {
        private Action? _release = release;

        public void Dispose()
        {
            // Clear this first, because handlers of the change can end up here again.
            var release = _release;
            _release = null;
            release?.Invoke();
        }
    }
}

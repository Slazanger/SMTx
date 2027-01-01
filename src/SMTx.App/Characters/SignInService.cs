using System.Collections.Immutable;
using System.Diagnostics;
using SMTx.App.Live;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Characters;
using SMTx.Core.Maps;
using SMTx.Core.Sources;
using SMTx.Eve.Esi;
using SMTx.Eve.SignIn;
using SMTx.Eve.Web;

namespace SMTx.App.Characters;

/// <summary>
/// The player's signed-in characters, and the data EVE provides about them. It outlives the shell. Use it on the UI thread. Tokens are only sent to EVE and to the
/// operating system's credential store.
/// </summary>
public sealed class SignInService : IDisposable
{
    /// <summary>After this long, nobody is expected to return from the browser.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(10);

    private static readonly TimeSpan FleetHolds = TimeSpan.FromMinutes(1.5);

    private readonly MapData _map;
    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly LiveSituation _situation;
    private readonly SettingsService _settings;
    private readonly ISystemServices _services;
    private readonly ITokenStore? _store;
    private readonly TimeProvider _time;
    private readonly Action<Action> _onUiThread;
    private readonly string? _builtInClient;
    private readonly SsoClient? _sso;
    private readonly Dictionary<CharacterId, SignedIn> _characters = [];
    private CancellationTokenSource? _signingIn;
    private bool _disposed;

    /// <param name="store">Null if this computer has none. The player then has to sign in again after each start.</param>
    /// <param name="onUiThread">Runs something on the UI thread, soon.</param>
    /// <param name="builtInClient">The client ID included in this build. Takes precedence over one entered by the player.</param>
    /// <param name="port">The port the browser returns to. Only tests use a different one.</param>
    /// <param name="callback">The address the browser returns to instead, on phones.</param>
    public SignInService(
        MapData map, LiveData live, WorldData world, LiveSituation situation, SettingsService settings, ISystemServices services, ITokenStore? store, TimeProvider time, Action<Action> onUiThread,
        string? builtInClient = null, int port = SsoClient.DefaultPort, AppCallback? callback = null)
    {
        (_map, _live, _world, _situation, _settings, _services, _store, _time, _onUiThread) = (map, live, world, situation, settings, services, store, time, onUiThread);
        _builtInClient = builtInClient;
        _sso = world.Web is { } web ? new SsoClient(web, time, port, callback) : null;
        Callback = callback?.Address ?? SsoClient.Callback;
        world.Changed += OnWorldChanged;
        world.UsesChanged += Refresh;
        live.CharactersChanged += Refresh;
        foreach (var saved in Settings.Characters ?? [])
        {
            Restore(saved);
        }
    }

    /// <summary>Raised when a character signs in or out, or when something fails or recovers.</summary>
    public event Action? Changed;

    /// <summary>The callback address that must be registered at EVE, which the browser returns to.</summary>
    public string Callback { get; }

    public bool HasInternet => _sso is not null;

    /// <summary>Whether the player is currently signing in in the browser.</summary>
    public bool IsWaiting => _signingIn is not null;

    /// <summary>What went wrong with the player's last request. Null if nothing did.</summary>
    public string? Problem { get; private set; }

    /// <summary>Whether there is an EVE application to sign in to.</summary>
    public bool HasClient => Client is not null;

    /// <summary>Whether this build includes a client ID, so that the player does not need one.</summary>
    public bool HasBuiltInClient => _builtInClient is not null;

    /// <summary>The status of EVE's responses for these characters: that of the worst one.</summary>
    public SourceStatus Status
    {
        get
        {
            if (_characters.Count == 0)
            {
                return new(SourceState.Off);
            }

            var problems = _characters.Values.Where(character => character.IsLost).Select(character => Strings.Format(Strings.SignInLost, character.Name)).ToList();
            var status = WorldData.Worst([.. _characters.Values.Where(character => character.Feed is not null).SelectMany(character => new[] { character.Feed!.Presence.Status, character.Feed.Location.Status, character.Feed.Standings.Status, character.Feed.Fleet.Status, character.Feed.Clones.Status })]);
            return problems.Count == 0 ? status : status with { State = SourceState.Unavailable, Problem = string.Join('\n', problems.Append(status.Problem).OfType<string>()) };
        }
    }

    private string? Client => _builtInClient ?? (string.IsNullOrWhiteSpace(Settings.Client) ? null : Settings.Client.Trim());

    private SignInSettings Settings => _settings.Current.SignIn;

    public bool IsSignedIn(CharacterId? id) => id is { } character && _characters.ContainsKey(character);

    /// <summary>The characters that granted the app a permission, each with the session to use it.</summary>
    internal IEnumerable<(string Name, EsiSession Session)> Allowing(string scope) => _characters.Values
        .Where(character => !character.IsLost && character.Feed?.Session.Allowed?.Contains(scope) == true).Select(character => (character.Name, character.Feed!.Session));

    /// <summary>Whether a character is signed in and EVE still accepts the sign-in.</summary>
    internal bool Works(string name) => _characters.Values.Any(character => character.Name == name && !character.IsLost);

    /// <summary>Whether a character has not granted the app a permission. False while that is unknown.</summary>
    internal bool LacksPermission(string name, string scope) => _characters.Values.Any(character => character.Name == name && character.Feed?.Session.Allowed?.Contains(scope) == false);

    /// <summary>All permissions a character has granted the app. Null while they are unknown.</summary>
    internal IReadOnlyCollection<string>? PermissionsOf(CharacterId id) => _characters.GetValueOrDefault(id)?.Feed?.Session.Allowed;

    /// <summary>Whether EVE has recently reported if a character's client is running.</summary>
    internal bool KnowsPresenceOf(CharacterId id) => _characters.GetValueOrDefault(id)?.Feed?.Presence is { Status.State: SourceState.Live, Last: not null };

    /// <summary>Whether a character is signed in, but EVE cannot currently be asked about them.</summary>
    internal bool IsUnanswered(CharacterId id) => _characters.TryGetValue(id, out var character) && !character.IsLost
        && (!HasInternet || character.Feed is { Presence.Status.State: SourceState.Unavailable } or { Location.Status.State: SourceState.Unavailable });

    /// <summary>A character's clones, as last reported by EVE. Null if never reported.</summary>
    internal CloneState? ClonesOf(CharacterId id) => _characters.GetValueOrDefault(id)?.Feed?.Clones.Value;

    internal SourceStatus CloneStatusOf(CharacterId id) => _characters.GetValueOrDefault(id)?.Feed?.Clones.Status ?? new(SourceState.Off);

    /// <summary>The time of a character's last location reported by EVE. Null if never reported.</summary>
    internal DateTimeOffset? LocatedAt(CharacterId id) => _characters.GetValueOrDefault(id)?.Feed?.Location.Last?.Time;

    /// <summary>Whether any signed-in character has allowed the app to read their fleet.</summary>
    public bool MayReadFleet => Allowing(Scopes.Fleet).Any();

    /// <summary>The active character's fleet, or that of another character who can see its members. Null while nothing is known.</summary>
    public Fleet? Fleet { get; private set; }

    /// <summary>Called when the settings may require something different.</summary>
    public void Look()
    {
        Refresh();
        RaiseChanged();
    }

    /// <summary>EVE no longer accepts the sign-in, or it could not be read, so the player has to sign in again.</summary>
    public bool IsLost(CharacterId? id) => id is { } character && _characters.TryGetValue(character, out var found) && found.IsLost;

    /// <summary>Sends the player to EVE's sign-in page, and waits for them to return.</summary>
    public async Task SignInAsync()
    {
        if (_sso is null || Client is not { } client || IsWaiting || _disposed)
        {
            return;
        }

        // Clones can be in structures, whose names are only available to characters with permission to read them.
        string[] scopes =
        [
            .. new[]
            {
                Scopes.Always, Settings.Contacts ? Scopes.Standings : [], Settings.Waypoints ? [Scopes.Waypoints] : [], Settings.Structures ? Scopes.Structures : [], Settings.Fleet ? [Scopes.Fleet] : [],
                Settings.Clones ? [.. Scopes.Clones, Scopes.ReadStructures] : [],
            }.SelectMany(some => some).Distinct(),
        ];
        var pages = new SignInPages(Strings.SignInPageDone, Strings.SignInPageFailed);
        using var cancel = _signingIn = new CancellationTokenSource(Timeout, _time);
        Problem = null;
        RaiseChanged();
        try
        {
            var tokens = await _sso.SignInAsync(client, scopes, OpenAsync, pages, cancel.Token);
            OnUi(() => Take(client, tokens));
        }
        catch (OperationCanceledException)
        {
            // Cancelled by the player, or timed out.
        }
        catch (SourceException error)
        {
            Trace.TraceWarning($"Signing in failed: {error.Message}");
            OnUi(() => Problem = error.Code == "denied" ? Strings.SignInDenied : Strings.Format(Strings.SignInFailed, error.Message));
        }
        finally
        {
            OnUi(() =>
            {
                _signingIn = null;
                RaiseChanged();
            });
        }
    }

    public void Cancel() => _signingIn?.Cancel();

    /// <summary>Removes a character's sign-in, both here and at EVE.</summary>
    public async Task SignOutAsync(CharacterId id)
    {
        if (!_characters.Remove(id, out var character))
        {
            return;
        }

        character.IsGone = true;
        Problem = null;
        _settings.Change(s => s with { SignIn = s.SignIn with { Characters = [.. (s.SignIn.Characters ?? []).Where(saved => saved.Id != id.Value)] } });
        _live.SignedIn(character.Name, id, false);
        Refresh();
        RaiseChanged();
        string? problem = null;
        try
        {
            if (_store is not null)
            {
                await _store.DeleteAsync(id, CancellationToken.None);
            }
        }
        catch (TokenStoreException error)
        {
            Trace.TraceWarning($"A sign-in was not deleted: {error.Message}");
            problem = Strings.Format(Strings.SignOutNotForgotten, error.Message);
        }

        try
        {
            if (character is { Feed.Session: { } session, IsLost: false })
            {
                await session.RevokeAsync(CancellationToken.None);
            }
        }
        catch (SourceException error)
        {
            Trace.TraceWarning($"EVE was not told that a character signed out: {error.Message}");
            problem ??= Strings.Format(Strings.SignOutNotTold, error.Message);
        }

        character.Feed?.Dispose();
        if (problem is not null)
        {
            OnUi(() =>
            {
                Problem = problem;
                RaiseChanged();
            });
        }
    }

    public void Dispose()
    {
        _disposed = true;
        _signingIn?.Cancel();
        _world.Changed -= OnWorldChanged;
        _world.UsesChanged -= Refresh;
        _live.CharactersChanged -= Refresh;
        foreach (var character in _characters.Values)
        {
            character.IsGone = true;
            character.Feed?.Dispose();
        }
    }

    /// <summary>The browser has to be opened on the UI thread, but this is called from another.</summary>
    private Task OpenAsync(Uri page)
    {
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _onUiThread(async () =>
        {
            try
            {
                if (await _services.OpenAsync(page))
                {
                    opened.SetResult();
                }
                else
                {
                    opened.SetException(new SourceException(Strings.PageNotOpened));
                }
            }
            catch (Exception error)
            {
                opened.SetException(new SourceException(error.Message, inner: error));
            }
        });
        return opened.Task;
    }

    private void Take(string client, SsoTokens tokens)
    {
        var (id, name) = (tokens.Character, tokens.Name);
        if (_characters.Remove(id, out var before))
        {
            before.IsGone = true;
            before.Feed?.Dispose();
        }

        var character = new SignedIn(id, name);
        _characters[id] = character;
        _live.SignedIn(name, id, true);
        Start(character, EsiSession.Start(_sso!, _time, client, tokens));
        var saved = new SavedSignIn(id.Value, name, client);
        _settings.Change(s => s with { SignIn = s.SignIn with { Characters = [.. (s.SignIn.Characters ?? []).Where(other => other.Id != id.Value), saved] } });
        _ = SaveAsync(character, tokens.RefreshToken);
        Trace.TraceInformation("A character signed in.");
    }

    /// <summary>Resumes a character's sign-in from an earlier session.</summary>
    private async void Restore(SavedSignIn saved)
    {
        var id = new CharacterId(saved.Id);
        var character = _characters[id] = new SignedIn(id, saved.Name);
        _live.SignedIn(saved.Name, id, true);
        string? token = null;
        try
        {
            token = _store is null ? null : await _store.LoadAsync(id, CancellationToken.None);
        }
        catch (TokenStoreException error)
        {
            Trace.TraceWarning($"A sign-in cannot be read: {error.Message}");
            Problem = Strings.Format(Strings.SignInNotRead, error.Message);
        }

        if (character.IsGone)
        {
            return;
        }

        if (token is null)
        {
            Trace.TraceWarning("A character has to sign in again, because its sign-in is not in the credential store.");
            character.IsLost = true;
        }
        else if (_sso is not null)
        {
            Start(character, new EsiSession(_sso, _time, saved.Client, id, token));
        }

        RaiseChanged();
    }

    private void Start(SignedIn character, EsiSession session)
    {
        var feed = character.Feed = new CharacterFeed(_world.Esi!, session, _time, () => _live.HasLogsOf(character.Id));

        // Save immediately, and not on the UI thread: this may be the only refresh token that still works.
        session.Renewed += token => _ = SaveAsync(character, token);
        session.Lost += () => OnUi(() =>
        {
            Trace.TraceWarning("A character has to sign in again, because EVE no longer accepts its sign-in.");
            character.IsLost = true;
            feed.Presence.Want(false);
            feed.Location.Want(false);
            feed.Fleet.Want(false);
            feed.Clones.Want(false);
            Refresh();
            RaiseChanged();
        });
        feed.Presence.Changed += () => OnUi(() => Look(character, feed));
        feed.Location.Changed += () => OnUi(() => Look(character, feed));
        feed.Standings.Changed += () => OnUi(() => Look(character, feed));
        feed.Fleet.Changed += () => OnUi(() => Look(character, feed));
        feed.Clones.Changed += () => OnUi(() => Look(character, feed));
        feed.Presence.Want(true);
        feed.Location.Want(true);
        Refresh();
    }

    private void Look(SignedIn character, CharacterFeed feed)
    {
        if (character.IsGone)
        {
            return;
        }

        if (feed.Presence is { Status.State: SourceState.Live, Last: { } presence })
        {
            _live.Present(character.Id, presence.Value.IsOnline, presence.Time);
        }

        Locate(character);
        Refresh();
        RaiseChanged();
    }

    private void Locate(SignedIn character)
    {
        if (character.Feed?.Location.Last is { } location)
        {
            // Wormhole systems and the like are not on the map, but they do have names.
            var system = location.Value.System;
            bool isOnMap = _map.Find(system) is not null;
            _live.Located(character.Id, isOnMap ? system : null, isOnMap ? _map[system].Name.English : _world.NameOf(system.Value), location.Time);
        }
    }

    /// <summary>Contacts are requested for all characters while something shows standings, because characters can disagree. Fleets are requested for all
    /// characters in the game, because any of them can be the boss. Clones are requested while the characters window is open, or while they are shown on the map.</summary>
    private void Refresh()
    {
        if (_disposed)
        {
            return;
        }

        var active = _live.ActiveCharacter?.Id is { } id ? _characters.GetValueOrDefault(id) : null;
        bool wanted = _world.IsUsed(WorldParts.Standings);
        bool clones = _world.IsUsed(WorldParts.Clones) || _settings.Current.Layers is { Homes: true } or { Clones: true };
        bool fleet = _settings.Current.Layers.Fleet || _world.IsUsed(WorldParts.Fleet);
        foreach (var character in _characters.Values)
        {
            character.Feed?.Standings.Want(wanted && !character.IsLost);
            character.Feed?.Fleet.Want(fleet && !character.IsLost && character.Feed.Presence.Value is { IsOnline: true } && character.Feed.Session.Allowed?.Contains(Scopes.Fleet) == true);
            character.Feed?.Clones.Want(clones && !character.IsLost && character.Feed.Session.Allowed is { } allowed && Scopes.Clones.All(allowed.Contains));
        }

        // Fleet data from a while ago is no longer meaningful.
        var fleets = _characters.Values.Where(character => character.Feed?.Fleet is { Status.State: not SourceState.Off, Last: { } last } && _time.GetUtcNow() - last.Time <= FleetHolds)
            .OrderByDescending(character => character.Feed!.Fleet.Value!.State == FleetState.Boss).ThenByDescending(character => character == active);
        Fleet = fleets.FirstOrDefault()?.Feed!.Fleet.Value;
        _situation.Take(_live.Active, [.. _characters.Values.Where(character => !character.IsLost).Select(Opinion)], _live.Characters.Length > 1);

        static CharacterStandings Opinion(SignedIn character) =>
            new(character.Name, character.Feed?.Standings.Value, character.Feed?.Session.Allowed is not { } allowed || Scopes.Standings.Any(allowed.Contains));
    }

    private async Task SaveAsync(SignedIn character, string token)
    {
        try
        {
            if (_store is null)
            {
                throw new TokenStoreException(Strings.NoTokenStore);
            }

            if (!character.IsGone)
            {
                await _store.SaveAsync(character.Id, token, CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (TokenStoreException error)
        {
            Trace.TraceWarning($"A sign-in was not saved: {error.Message}");
            OnUi(() =>
            {
                Problem = Strings.Format(Strings.SignInNotSaved, error.Message);
                RaiseChanged();
            });
        }
    }

    private void OnWorldChanged(WorldParts parts)
    {
        if (parts.HasFlag(WorldParts.Names))
        {
            foreach (var character in _characters.Values)
            {
                Locate(character);
            }
        }
    }

    private void OnUi(Action action) => _onUiThread(() =>
    {
        if (!_disposed)
        {
            action();
        }
    });

    private void RaiseChanged() => Changed?.Invoke();

    private sealed class SignedIn(CharacterId id, string name)
    {
        // Read by other threads.
        private volatile bool _isGone;

        public CharacterId Id => id;

        public string Name => name;

        public CharacterFeed? Feed { get; set; }

        public bool IsLost { get; set; }

        /// <summary>Whether the character has signed out, or signed in again. Nothing may be saved for this sign-in any longer.</summary>
        public bool IsGone
        {
            get => _isGone;
            set => _isGone = value;
        }
    }
}

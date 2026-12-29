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
/// The characters that the player signed in, and what EVE tells about them. It outlives the shell. Use it on the UI thread. Tokens go only to EVE and to the
/// operating system's credential store.
/// </summary>
public sealed class SignInService : IDisposable
{
    /// <summary>After this, nobody comes back from the browser any more.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(10);

    private static readonly TimeSpan FleetHolds = TimeSpan.FromMinutes(1.5);

    private readonly MapData _map;
    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly Situation _situation;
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

    /// <param name="store">Null if this computer has none. Then the player signs in again after each start.</param>
    /// <param name="onUiThread">Runs something on the UI thread, soon.</param>
    /// <param name="builtInClient">The client ID that this build came with. It goes before one that the player entered.</param>
    /// <param name="port">Where the browser comes back to. Only tests use another one.</param>
    /// <param name="callback">Where it comes back to instead, on phones.</param>
    public SignInService(
        MapData map, LiveData live, WorldData world, Situation situation, SettingsService settings, ISystemServices services, ITokenStore? store, TimeProvider time, Action<Action> onUiThread,
        string? builtInClient = null, int port = SsoClient.UsualPort, AppCallback? callback = null)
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

    /// <summary>Somebody signed in or out, or something went wrong or right again.</summary>
    public event Action? Changed;

    /// <summary>What has to be registered at EVE as the place that the browser comes back to.</summary>
    public string Callback { get; }

    public bool HasInternet => _sso is not null;

    /// <summary>The player is in the browser now.</summary>
    public bool IsWaiting => _signingIn is not null;

    /// <summary>What went wrong with the last thing the player asked for. Null if nothing did.</summary>
    public string? Problem { get; private set; }

    /// <summary>Whether EVE knows an application to sign in to.</summary>
    public bool HasClient => Client is not null;

    /// <summary>Whether this build came with a client ID, so that the player needs none.</summary>
    public bool HasBuiltInClient => _builtInClient is not null;

    /// <summary>How EVE answers about these characters: as badly as for the worst of them.</summary>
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

    private SignInSettings Settings => _settings.Current.SignIn ?? new();

    public bool IsSignedIn(CharacterId? id) => id is { } character && _characters.ContainsKey(character);

    /// <summary>Characters that allowed the app to do something, and the way to do it for them.</summary>
    internal IEnumerable<(string Name, EsiSession Session)> Allowing(string scope) => _characters.Values
        .Where(character => !character.IsLost && character.Feed?.Session.Allowed?.Contains(scope) == true).Select(character => (character.Name, character.Feed!.Session));

    /// <summary>A character is signed in, and EVE still accepts it.</summary>
    internal bool Works(string name) => _characters.Values.Any(character => character.Name == name && !character.IsLost);

    /// <summary>A character did not allow the app something. False while that is not known yet.</summary>
    internal bool Refuses(string name, string scope) => _characters.Values.Any(character => character.Name == name && character.Feed?.Session.Allowed?.Contains(scope) == false);

    /// <summary>Everything a character allowed the app. Null while that is not known.</summary>
    internal IReadOnlyCollection<string>? PermissionsOf(CharacterId id) => _characters.GetValueOrDefault(id)?.Feed?.Session.Allowed;

    /// <summary>EVE said lately whether the client of a character runs.</summary>
    internal bool KnowsPresenceOf(CharacterId id) => _characters.GetValueOrDefault(id)?.Feed?.Presence is { Status.State: SourceState.Live, Last: not null };

    /// <summary>A character is signed in, but EVE cannot be asked about them now.</summary>
    internal bool IsUnanswered(CharacterId id) => _characters.TryGetValue(id, out var character) && !character.IsLost
        && (!HasInternet || character.Feed is { Presence.Status.State: SourceState.Unavailable } or { Location.Status.State: SourceState.Unavailable });

    /// <summary>The clones of a character as EVE last told them. Null if it never did.</summary>
    internal CloneState? ClonesOf(CharacterId id) => _characters.GetValueOrDefault(id)?.Feed?.Clones.Value;

    internal SourceStatus CloneStatusOf(CharacterId id) => _characters.GetValueOrDefault(id)?.Feed?.Clones.Status ?? new(SourceState.Off);

    /// <summary>For when EVE last said where a character is. Null if it never did.</summary>
    internal DateTimeOffset? LocatedAt(CharacterId id) => _characters.GetValueOrDefault(id)?.Feed?.Location.Last?.Time;

    /// <summary>Some character is signed in and allowed the app to read its fleet.</summary>
    public bool MayReadFleet => Allowing(Scopes.Fleet).Any();

    /// <summary>The fleet of the active character, or of another one that knows its members. Null while nothing is known.</summary>
    public Fleet? Fleet { get; private set; }

    /// <summary>The settings may want something else now.</summary>
    public void Look()
    {
        Refresh();
        Tell();
    }

    /// <summary>EVE no longer accepts the sign-in, or it could not be read, so the player has to do it again.</summary>
    public bool IsLost(CharacterId? id) => id is { } character && _characters.TryGetValue(character, out var found) && found.IsLost;

    /// <summary>Sends the player to EVE's page, and waits until they come back.</summary>
    public async Task SignInAsync()
    {
        if (_sso is null || Client is not { } client || IsWaiting || _disposed)
        {
            return;
        }

        // Clones can be in structures, and those have a name only for whoever may read them.
        string[] scopes =
        [
            .. new[]
            {
                Scopes.Always, Settings.Contacts ? Scopes.Standings : [], Settings.Waypoints ? [Scopes.Waypoints] : [], Settings.Structures ? Scopes.Structures : [], Settings.Fleet ? [Scopes.Fleet] : [],
                Settings.Clones ? [.. Scopes.Clones, Scopes.ReadStructures] : [],
            }.SelectMany(some => some).Distinct(),
        ];
        var pages = new SignInPages(Strings.SignInPageDone, Strings.SignInPageFailed);
        using var cancel = _signingIn = new CancellationTokenSource(Patience, _time);
        Problem = null;
        Tell();
        try
        {
            var tokens = await _sso.SignInAsync(client, scopes, OpenAsync, pages, cancel.Token);
            OnUi(() => Take(client, tokens));
        }
        catch (OperationCanceledException)
        {
            // The player, or the end of the patience.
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
                Tell();
            });
        }
    }

    public void Cancel() => _signingIn?.Cancel();

    /// <summary>Forgets a character here and at EVE.</summary>
    public async Task SignOutAsync(CharacterId id)
    {
        if (!_characters.Remove(id, out var character))
        {
            return;
        }

        character.IsGone = true;
        Problem = null;
        _settings.Change(s => s with { SignIn = (s.SignIn ?? new()) with { Characters = [.. (s.SignIn?.Characters ?? []).Where(saved => saved.Id != id.Value)] } });
        _live.SignedIn(character.Name, id, false);
        Refresh();
        Tell();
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
                Tell();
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

    /// <summary>The browser has to be opened on the UI thread, and this is asked from another.</summary>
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
        _settings.Change(s => s with { SignIn = (s.SignIn ?? new()) with { Characters = [.. (s.SignIn?.Characters ?? []).Where(other => other.Id != id.Value), saved] } });
        _ = SaveAsync(character, tokens.RefreshToken);
        Trace.TraceInformation("A character signed in.");
    }

    /// <summary>Goes on with a character from an earlier start.</summary>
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

        Tell();
    }

    private void Start(SignedIn character, EsiSession session)
    {
        var feed = character.Feed = new CharacterFeed(_world.Esi!, session, _time, () => _live.HasLogsOf(character.Id));

        // At once and not on the UI thread: this can be the only refresh token that still works.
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
            Tell();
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
        Tell();
    }

    private void Locate(SignedIn character)
    {
        if (character.Feed?.Location.Last is { } location)
        {
            // Wormholes and the like are not on the map, but they have a name.
            var system = location.Value.System;
            bool isOnMap = _map.Find(system) is not null;
            _live.Located(character.Id, isOnMap ? system : null, isOnMap ? _map[system].Name.English : _world.NameOf(system.Value), location.Time);
        }
    }

    /// <summary>Contacts are asked for while something shows standings, for everybody, because characters can disagree. Fleets are asked for all who are in the game, because the boss can be any of them. Clones are asked for while the window of the characters is open, or while they are on the map.</summary>
    private void Refresh()
    {
        if (_disposed)
        {
            return;
        }

        var active = _live.ActiveCharacter?.Id is { } id ? _characters.GetValueOrDefault(id) : null;
        bool wanted = _world.IsUsed(WorldParts.Standings);
        bool clones = _world.IsUsed(WorldParts.Clones) || _settings.Current.Live is { Homes: true } or { Clones: true };
        bool fleet = (_settings.Current.Fleet ?? new()).OnMap || _world.IsUsed(WorldParts.Fleet);
        foreach (var character in _characters.Values)
        {
            character.Feed?.Standings.Want(wanted && !character.IsLost);
            character.Feed?.Fleet.Want(fleet && !character.IsLost && character.Feed.Presence.Value is { IsOnline: true } && character.Feed.Session.Allowed?.Contains(Scopes.Fleet) == true);
            character.Feed?.Clones.Want(clones && !character.IsLost && character.Feed.Session.Allowed is { } allowed && Scopes.Clones.All(allowed.Contains));
        }

        // Where they were a while ago says nothing.
        var fleets = _characters.Values.Where(character => character.Feed?.Fleet is { Status.State: not SourceState.Off, Last: { } last } && _time.GetUtcNow() - last.Time <= FleetHolds)
            .OrderByDescending(character => character.Feed!.Fleet.Value!.State == FleetState.Boss).ThenByDescending(character => character == active);
        Fleet = fleets.FirstOrDefault()?.Feed!.Fleet.Value;
        _situation.Take(_live.Active, [.. _characters.Values.Where(character => !character.IsLost).Select(Opinion)], _live.Characters.Length > 1);

        static Opinion Opinion(SignedIn character) =>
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
                Tell();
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

    private void Tell() => Changed?.Invoke();

    private sealed class SignedIn(CharacterId id, string name)
    {
        // Read by other threads.
        private volatile bool _isGone;

        public CharacterId Id => id;

        public string Name => name;

        public CharacterFeed? Feed { get; set; }

        public bool IsLost { get; set; }

        /// <summary>Signed out, or signed in once more. Nothing may be saved for it any longer.</summary>
        public bool IsGone
        {
            get => _isGone;
            set => _isGone = value;
        }
    }
}

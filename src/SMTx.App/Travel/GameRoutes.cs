using System.Collections.Immutable;
using System.Diagnostics;
using SMTx.App.Characters;
using SMTx.App.Live;
using SMTx.App.Resources;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Eve.SignIn;
using SMTx.Eve.Travel;
using SMTx.Eve.Web;

namespace SMTx.App.Travel;

/// <summary>Sets routes in the game, and finds jump bridges there. Only for characters that are signed in and gave permission. Use it on the UI thread.</summary>
public sealed class GameRoutes : IDisposable
{
    // Three clicks in a row are sent to the game as one change.
    private static readonly TimeSpan SendDelay = TimeSpan.FromMilliseconds(700);

    private readonly RouteService _routes;
    private readonly SignInService _signIn;
    private readonly TimeProvider _time;
    private readonly Action<Action> _onUiThread;
    private readonly Autopilot? _autopilot;
    private readonly BridgeSearch? _search;
    private readonly Dictionary<string, CancellationTokenSource> _setting = [];
    private readonly Dictionary<string, ImmutableArray<long>> _set = [];
    private readonly CancellationTokenSource _end = new();
    private readonly Dictionary<string, string> _news = [];

    // The characters that the last change was for.
    private ImmutableArray<string> _last = [];

    public GameRoutes(MapData map, WorldData world, RouteService routes, SignInService signIn, TimeProvider time, Action<Action> onUiThread)
    {
        (_routes, _signIn, _time, _onUiThread) = (routes, signIn, time, onUiThread);
        if (world.Esi is { } esi)
        {
            (_autopilot, _search) = (new Autopilot(esi, time), new BridgeSearch(esi, new SystemNames(map)));
        }

        routes.Planned += OnPlanned;
        routes.RouteChanged += OnRouteChanged;
    }

    public event Action? Changed;

    /// <summary>The result of the last change, or why it did nothing. One line for each character involved.</summary>
    public string? RouteNews => _last.Select(NewsOf).OfType<string>().ToArray() is { Length: > 0 } news ? string.Join('\n', news) : null;

    /// <summary>The same for the search for jump bridges.</summary>
    public string? SearchNews { get; private set; }

    public bool IsSearching { get; private set; }

    /// <summary>The active character is signed in and allows the app to set waypoints.</summary>
    public bool CanSet => _routes.Traveller is { } character && MayBeSet(character);

    public bool CanSearch => _signIn.Allowing(Scopes.SearchStructures).Any() && !IsSearching;

    /// <summary>The result of the last change for one character. Null if there is nothing to report.</summary>
    public string? NewsOf(string character) => _news.GetValueOrDefault(character);

    /// <summary>Why a character's routes cannot be set in the game. Null if they can, or if that is not known yet.</summary>
    public string? ObstacleFor(string character) => _autopilot is null ? Strings.ValueNoInternet
        : !_signIn.Works(character) ? Strings.ReasonNotSignedIn
        : _signIn.LacksPermission(character, Scopes.Waypoints) ? Strings.ReasonNotAllowed
        : !_routes.Settings.InGame ? Strings.ReasonTurnedOff
        : null;

    /// <summary>Sets the active character's route in the game now.</summary>
    public void Set()
    {
        if (_routes.Traveller is { } character)
        {
            _last = [character];
            _ = SetAsync(character, TimeSpan.Zero);
        }
    }

    /// <summary>Searches for jump bridges that the signed-in characters have access to.</summary>
    public async Task SearchAsync()
    {
        if (_search is null || IsSearching)
        {
            return;
        }

        (IsSearching, SearchNews) = (true, null);
        Changed?.Invoke();
        var problems = new List<string>();
        var (found, unread) = (new HashSet<long?>(), new HashSet<long>());
        int changes = 0;
        foreach (var (name, session) in _signIn.Allowing(Scopes.SearchStructures).ToList())
        {
            try
            {
                var answer = await _search.FindAsync(session, _end.Token);
                found.UnionWith(answer.Ends.Select(end => end.Structure)); // most characters see the same ones
                unread.UnionWith(answer.Unread);
                changes += _routes.Learn(answer.Ends);
                if (answer.Problem is { } problem)
                {
                    Trace.TraceWarning($"Searching jump bridges, in part: {problem.Message}");
                    problems.Add($"{name}: {problem.Message}");
                }
            }
            catch (SourceException error)
            {
                Trace.TraceWarning($"Searching jump bridges: {error.Message}");
                problems.Add($"{name}: {error.Message}");
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        SearchNews = string.Join('\n', problems.Prepend(Strings.Format(Strings.BridgesFound, found.Count, changes) + (unread.Count > 0 ? " " + Strings.Format(Strings.BridgesUnread, unread.Count) : "")));
        IsSearching = false;
        Changed?.Invoke();
    }

    public void Dispose()
    {
        _routes.Planned -= OnPlanned;
        _routes.RouteChanged -= OnRouteChanged;
        _end.Cancel();
    }

    private void OnPlanned(ImmutableArray<string> characters)
    {
        _last = characters;
        foreach (string character in characters)
        {
            if (_routes.Settings.InGame && !_routes.IsOnlyPlan(character) && MayBeSet(character))
            {
                // The current message stays until the game answers.
                _ = SetAsync(character, SendDelay);
                continue;
            }

            // A single character's reason is shown under the options. With several characters, none may be skipped without saying so.
            SetMessage(character, !_routes.HasStops(character) || !_routes.Settings.InGame ? null
                : _routes.IsOnlyPlan(character) && MayBeSet(character) ? Strings.Format(Strings.RouteOnlyPlanned, character)
                : characters.Length > 1 && ObstacleFor(character) is { } reason ? Strings.Format(Strings.RouteNotSetInGame, character, reason)
                : null);
        }

        Changed?.Invoke();
    }

    // Only for characters with a route set by this app in the game, and only if that route is now different.
    private void OnRouteChanged(ImmutableArray<string> characters)
    {
        if (_routes.Settings.InGame)
        {
            foreach (string character in characters.Where(character => !_routes.IsOnlyPlan(character) && _set.ContainsKey(character)))
            {
                _last = _last.Contains(character) ? _last : _last.Add(character);
                _ = SetAsync(character, SendDelay, onlyIfOther: true);
            }
        }
    }

    private bool MayBeSet(string character) => _signIn.Allowing(Scopes.Waypoints).Any(other => other.Name == character);

    private async Task SetAsync(string character, TimeSpan wait, bool onlyIfOther = false)
    {
        if (_autopilot is null || _signIn.Allowing(Scopes.Waypoints).FirstOrDefault(other => other.Name == character) is not { Session: { } session })
        {
            return;
        }

        if (_setting.Remove(character, out var before))
        {
            // Not CancelAsync: while that is awaited, another change could come in and not find this one.
            before.Cancel();
        }

        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(_end.Token);
        _setting[character] = cancel;
        try
        {
            await Task.Delay(wait, _time, cancel.Token);

            // ESI cannot clear a route. A route that ends at the character's location has the same effect, as in SMT.
            bool hasStops = _routes.HasStops(character);
            var places = hasStops ? RouteText.GameWaypoints(_routes.Find(character), _routes.Settings.EverySystem) : _routes.PlaceOf(character) is { } here ? [here.Value] : [];
            if (places.IsEmpty)
            {
                ReportMessage(character, null); // the last answer was about a different route
                return;
            }

            if (onlyIfOther && _set.TryGetValue(character, out var set) && set.SequenceEqual(places))
            {
                return;
            }

            _set.Remove(character);
            var (failed, problem) = await _autopilot.SetAsync(session, places, clear: true, cancel.Token);
            if (failed < places.Length && hasStops)
            {
                _set[character] = places;
            }

            if (problem is not null)
            {
                Trace.TraceWarning($"Setting a route in the game, {failed} of {places.Length} failed: {problem.Message}");
            }

            ReportMessage(character, failed == places.Length ? Strings.Format(Strings.RouteNotSetInGame, character, problem!.Message)
                : problem is not null ? Strings.Format(Strings.RoutePartlySetInGame, character, failed, problem.Message)
                : Strings.Format(hasStops ? Strings.RouteSetInGame : Strings.RouteClearedInGame, character));
        }
        catch (OperationCanceledException)
        {
            // The player changed the route again, or is closing the app.
        }
        catch (SourceException error)
        {
            Trace.TraceWarning($"Setting a route in the game: {error.Message}");
            ReportMessage(character, Strings.Format(Strings.RouteNotSetInGame, character, error.Message));
        }
        finally
        {
            if (_setting.GetValueOrDefault(character) == cancel)
            {
                _setting.Remove(character);
            }
        }
    }

    private void SetMessage(string character, string? news)
    {
        if (news is null)
        {
            _news.Remove(character);
        }
        else
        {
            _news[character] = news;
        }
    }

    private void ReportMessage(string character, string? news) => _onUiThread(() =>
    {
        SetMessage(character, news);
        Changed?.Invoke();
    });
}

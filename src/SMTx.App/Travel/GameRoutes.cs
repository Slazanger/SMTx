using System.Collections.Immutable;
using SMTx.App.Characters;
using SMTx.App.Live;
using SMTx.App.Resources;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Eve.SignIn;
using SMTx.Eve.Travel;
using SMTx.Eve.Web;

namespace SMTx.App.Travel;

/// <summary>Carries routes into the game, and finds jump bridges there. Only for characters that are signed in and allowed it. Use it on the UI thread.</summary>
public sealed class GameRoutes : IDisposable
{
    // Three clicks in a row are one change for the game.
    private static readonly TimeSpan Calm = TimeSpan.FromMilliseconds(700);

    private readonly RouteService _routes;
    private readonly SignInService _signIn;
    private readonly TimeProvider _time;
    private readonly Action<Action> _onUiThread;
    private readonly Autopilot? _autopilot;
    private readonly BridgeSearch? _search;
    private readonly Dictionary<string, CancellationTokenSource> _setting = [];
    private readonly CancellationTokenSource _end = new();

    public GameRoutes(MapData map, WorldData world, RouteService routes, SignInService signIn, TimeProvider time, Action<Action> onUiThread)
    {
        (_routes, _signIn, _time, _onUiThread) = (routes, signIn, time, onUiThread);
        if (world.Esi is { } esi)
        {
            (_autopilot, _search) = (new Autopilot(esi, time), new BridgeSearch(esi, new SystemNames(map)));
        }

        routes.Planned += OnPlanned;
    }

    public event Action? Changed;

    /// <summary>What was done last, or why it was not.</summary>
    public string? RouteNews { get; private set; }

    /// <summary>The same for the search for jump bridges.</summary>
    public string? SearchNews { get; private set; }

    public bool IsSearching { get; private set; }

    /// <summary>Somebody is signed in and allowed the app to set waypoints.</summary>
    public bool CanSet => _signIn.Allowing(Scopes.Waypoints).Any();

    public bool CanSearch => _signIn.Allowing(Scopes.SearchStructures).Any() && !IsSearching;

    /// <summary>Sets the way of the active character in the game now.</summary>
    public void Set()
    {
        if (_routes.Traveller is { } character)
        {
            _ = SetAsync(character, TimeSpan.Zero);
        }
    }

    /// <summary>Asks for the jump bridges that every signed-in character may see.</summary>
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
            }
            catch (SourceException error)
            {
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
        _end.Cancel();
    }

    private void OnPlanned(ImmutableArray<string> characters)
    {
        if (_routes.Settings.InGame)
        {
            foreach (string character in characters)
            {
                _ = SetAsync(character, Calm);
            }
        }
    }

    private async Task SetAsync(string character, TimeSpan wait)
    {
        if (_autopilot is null || _signIn.Allowing(Scopes.Waypoints).FirstOrDefault(other => other.Name == character) is not { Session: { } session })
        {
            return;
        }

        if (_setting.Remove(character, out var before))
        {
            await before.CancelAsync();
        }

        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(_end.Token);
        _setting[character] = cancel;
        try
        {
            await Task.Delay(wait, _time, cancel.Token);

            // Nothing to go to: the game has no way to be told so.
            var places = RouteText.GameWaypoints(_routes.Find(character), _routes.Settings.EverySystem);
            if (!places.IsEmpty)
            {
                await _autopilot.SetAsync(session, places, clear: true, cancel.Token);
                Say(Strings.Format(Strings.RouteSetInGame, character));
            }
        }
        catch (OperationCanceledException)
        {
            // The player changed the route again, or closes the app.
        }
        catch (SourceException error)
        {
            Say(Strings.Format(Strings.RouteNotSetInGame, character, error.Message));
        }
        finally
        {
            if (_setting.GetValueOrDefault(character) == cancel)
            {
                _setting.Remove(character);
            }
        }
    }

    private void Say(string news) => _onUiThread(() =>
    {
        RouteNews = news;
        Changed?.Invoke();
    });
}

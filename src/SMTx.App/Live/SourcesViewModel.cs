using System.Collections.Immutable;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Characters;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.Core.Sources;

namespace SMTx.App.Live;

/// <summary>How one source is doing, in words and with a shape for each state, because colour alone is not enough.</summary>
/// <param name="Text">Its name, and its state if that is not simply good.</param>
/// <param name="Label">The same in fewer words, for the bar.</param>
/// <param name="Hint">Everything there is to say.</param>
/// <param name="Open">Shows more, for those who cannot hover.</param>
public record SourceItem(string Text, string Label, string Hint, string Icon, StatusTone Tone, IRelayCommand Open)
{
    /// <summary>The player should know, because something is out of date or missing.</summary>
    public bool IsTrouble => Tone is StatusTone.Attention or StatusTone.Error;
}

/// <summary>What EVE says about the signed-in characters, with those it no longer says anything about.</summary>
public sealed record CharacterSourceItem(SourceItem About, IReadOnlyList<CharacterItem> Affected, IRelayCommand SignIn) : SourceItem(About)
{
    public bool HasAffected => Affected.Count > 0;
}

/// <summary>Always in view, so that a quiet map is never mistaken for a broken one: every source, the server and EVE's clock.</summary>
public sealed class SourcesViewModel : ObservableObject, IDisposable
{
    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly SignInService _signIn;
    private readonly CharacterList _characters;
    private readonly bool _hasLogs;
    private readonly Action _openSetup, _openCharacters, _openSignIn;
    private readonly Action<string> _notify;
    private readonly IDisposable _use;
    private string _time = "";

    /// <param name="hasLogs">Whether this device can have EVE's log files.</param>
    /// <param name="openSetup">Where the player chooses the logs.</param>
    /// <param name="openCharacters">Where the characters are.</param>
    /// <param name="openSignIn">Where the player signs in.</param>
    public SourcesViewModel(LiveData live, WorldData world, SignInService signIn, CharacterList characters, bool hasLogs, Action openSetup, Action openCharacters, Action openSignIn, Action<string> notify)
    {
        (_live, _world, _signIn, _characters, _hasLogs, _openSetup, _openCharacters, _openSignIn, _notify) = (live, world, signIn, characters, hasLogs, openSetup, openCharacters, openSignIn, notify);
        _use = world.Use(WorldParts.Server);
        live.StatusChanged += Refresh;
        live.Ticked += OnTicked;
        world.StatusChanged += Refresh;
        signIn.Changed += Refresh;
        characters.Changed += Refresh;
        Refresh();
        OnTicked();
    }

    public ImmutableArray<SourceItem> Items { get; private set; } = [];

    private int Troubles => Items.Count(item => item.IsTrouble);

    /// <summary>All of them in a few words, for where there is no room to name each.</summary>
    public Status Summary => Items.FirstOrDefault(item => item.Tone == StatusTone.Error) is { } error ? new(Strings.Format(Strings.SourcesTrouble, Troubles), error.Icon, error.Tone)
        : Items.FirstOrDefault(item => item.IsTrouble) is { } stale ? new(Strings.Format(Strings.SourcesTrouble, Troubles), stale.Icon, stale.Tone)
        : Items.Any(item => item.Tone == StatusTone.Good) ? new(Strings.SourcesFine, Icons.SourceLive, StatusTone.Good)
        : new(Strings.SourcesTitle, Icons.SourceOff, StatusTone.Idle);

    /// <summary>EVE's clock, which is UTC.</summary>
    public string EveTime => Strings.Format(Strings.EveTime, _time);

    private SourceStatus Esi => _world.StatusOf(WorldSource.Esi);

    /// <summary>Null while nothing is known, because there is no internet to ask.</summary>
    public string? Server => Esi.State == SourceState.Off ? null
        : _world.Server is not { } server ? Esi.State == SourceState.Unavailable ? Strings.ServerUnknown : null
        : server.IsVip ? Strings.ServerVip
        : Strings.Format(Strings.ServerPlayers, server.Players.ToString("N0", Strings.Culture));

    public string? ServerHint => _world.Server is { } server ? Strings.Format(Strings.ServerHint, server.Version, server.Start.UtcDateTime.ToString("t", Strings.Culture)) : Esi.Problem;

    public static string TextOf(SourceStatus status) => status.State switch
    {
        SourceState.Live => Strings.LogsLive,
        SourceState.Stale => Strings.LogsStale,
        SourceState.Unavailable => Strings.LogsUnavailable,
        _ => Strings.LogsOff,
    };

    /// <summary>What the player calls a source, and the same in fewer words for the bar.</summary>
    internal static (string Name, string Label) NameOf(WorldSource source) => source switch
    {
        WorldSource.Esi => (Strings.SourceEsi, Strings.SourceEsiShort),
        WorldSource.Kills => (Strings.SourceKills, Strings.SourceKills),
        WorldSource.Insurgencies => (Strings.SourceInsurgencies, Strings.SourceInsurgenciesShort),
        WorldSource.Wormholes => (Strings.SourceWormholes, Strings.SourceWormholesShort),
        WorldSource.Storms => (Strings.SourceStorms, Strings.SourceStorms),
        _ => throw new ArgumentOutOfRangeException(nameof(source), source, null),
    };

    public void Dispose()
    {
        _use.Dispose();
        _live.StatusChanged -= Refresh;
        _live.Ticked -= OnTicked;
        _world.StatusChanged -= Refresh;
        _signIn.Changed -= Refresh;
        _characters.Changed -= Refresh;
    }

    private void Refresh()
    {
        var items = new List<SourceItem>();
        if (_hasLogs)
        {
            items.Add(Make(TextOf(_live.Status), _live.Status.State == SourceState.Live ? Strings.SourceLogsShort : TextOf(_live.Status), _live.Status, _live.Folder, _openSetup));
        }

        if (_world.HasInternet && Esi.State == SourceState.Off)
        {
            // It is asked for as long as the app runs, so the first answer is on its way.
            string text = Strings.Format(Strings.SourceSays, Strings.SourceEsi, Strings.SourceStateUpdating);
            items.Add(Make(text, Strings.Format(Strings.SourceSays, Strings.SourceEsiShort, Strings.SourceStateUpdating), Esi, text, null) with { Icon = Icons.Again, Tone = StatusTone.Updating });
        }

        foreach (var source in Enum.GetValues<WorldSource>())
        {
            var (name, label) = NameOf(source);

            // The player can turn kills off, and then sees that they are.
            Add(name, label, _world.StatusOf(source), hideOff: source != WorldSource.Kills || !_world.HasInternet);
        }

        if (Add(Strings.SourceSignIn, Strings.SourceCharactersShort, _signIn.Status, hideOff: true, _openCharacters) is { } about)
        {
            CharacterItem[] affected = [.. _characters.Items.Where(item => item.SignIn is SignInState.Expired or SignInState.Unavailable)];
            items[^1] = new CharacterSourceItem(affected.Length > 0 ? about with { Label = Strings.Format(Strings.SourceCharactersStale, affected.Length) } : about, affected, new RelayCommand(_openSignIn));
        }

        Items = [.. items];
        OnPropertyChanged(string.Empty);

        SourceItem? Add(string name, string label, SourceStatus status, bool hideOff, Action? open = null)
        {
            if (status.State == SourceState.Off && hideOff)
            {
                return null;
            }

            string state = status.State switch
            {
                SourceState.Live => Strings.SourceStateLive,
                SourceState.Stale => Strings.SourceStateStale,
                SourceState.Unavailable => Strings.SourceStateUnavailable,
                _ => Strings.SourceStateOff,
            };
            string text = Strings.Format(Strings.SourceSays, name, state);
            bool isLive = status.State == SourceState.Live;
            items.Add(Make(isLive ? name : text, isLive ? label : Strings.Format(Strings.SourceSays, label, state), status, text, open));
            return items[^1];
        }
    }

    private SourceItem Make(string text, string label, SourceStatus status, string? about, Action? open)
    {
        string news = status.LastNews is { } time ? Strings.Format(Strings.SourceLastNews, time.UtcDateTime.ToString("t", Strings.Culture)) : "";
        string hint = string.Join('\n', new[] { about, news, status.Problem }.Where(line => !string.IsNullOrEmpty(line)));
        return new SourceItem(text, label, hint, IconOf(status.State), ToneOf(status.State), new RelayCommand(open ?? (() => _notify(hint.Replace("\n", " · ", StringComparison.Ordinal)))));
    }

    internal static string IconOf(SourceState state) => state switch
    {
        SourceState.Live => Icons.SourceLive,
        SourceState.Stale => Icons.SourceStale,
        SourceState.Unavailable => Icons.SourceUnavailable,
        _ => Icons.SourceOff,
    };

    private static StatusTone ToneOf(SourceState state) => state switch
    {
        SourceState.Live => StatusTone.Good,
        SourceState.Stale => StatusTone.Attention,
        SourceState.Unavailable => StatusTone.Error,
        _ => StatusTone.Idle,
    };

    private void OnTicked()
    {
        string time = _live.Now.UtcDateTime.ToString("HH:mm", CultureInfo.InvariantCulture);
        if (time != _time)
        {
            _time = time;
            OnPropertyChanged(nameof(EveTime));
        }
    }
}

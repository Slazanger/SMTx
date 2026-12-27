using System.Collections.Immutable;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Characters;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.Core.Sources;

namespace SMTx.App.Live;

/// <summary>How one source is doing, in words and with a shape for each state, because colour alone is not enough.</summary>
/// <param name="Text">Its name, and its state if that is not simply good.</param>
/// <param name="Hint">Everything there is to say.</param>
/// <param name="Open">Shows more, for those who cannot hover.</param>
public sealed record SourceItem(string Text, string Hint, string Icon, SKColor Colour, IRelayCommand Open);

/// <summary>Always in view, so that a quiet map is never mistaken for a broken one: every source, the server and EVE's clock.</summary>
public sealed class SourcesViewModel : ObservableObject, IDisposable
{
    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly SignInService _signIn;
    private readonly bool _hasLogs;
    private readonly Action _openSetup, _openCharacters;
    private readonly Action<string> _notify;
    private readonly IDisposable _use;
    private string _time = "";

    /// <param name="hasLogs">Whether this device can have EVE's log files.</param>
    /// <param name="openSetup">Where the player chooses the logs.</param>
    /// <param name="openCharacters">Where the player signs in.</param>
    public SourcesViewModel(LiveData live, WorldData world, SignInService signIn, bool hasLogs, Action openSetup, Action openCharacters, Action<string> notify)
    {
        (_live, _world, _signIn, _hasLogs, _openSetup, _openCharacters, _notify) = (live, world, signIn, hasLogs, openSetup, openCharacters, notify);
        _use = world.Use(WorldParts.Server);
        live.StatusChanged += Refresh;
        live.Ticked += OnTicked;
        world.StatusChanged += Refresh;
        signIn.Changed += Refresh;
        Refresh();
        OnTicked();
    }

    public ImmutableArray<SourceItem> Items { get; private set; } = [];

    /// <summary>EVE's clock, which is UTC.</summary>
    public string EveTime => Strings.Format(Strings.EveTime, _time);

    /// <summary>Null while nothing is known, because there is no internet to ask.</summary>
    public string? Server => _world.EsiStatus.State == SourceState.Off ? null
        : _world.Server is not { } server ? _world.EsiStatus.State == SourceState.Unavailable ? Strings.ServerUnknown : null
        : server.IsVip ? Strings.ServerVip
        : Strings.Format(Strings.ServerPlayers, server.Players.ToString("N0", Strings.Culture));

    public string? ServerHint => _world.Server is { } server ? Strings.Format(Strings.ServerHint, server.Version, server.Start.UtcDateTime.ToString("t", Strings.Culture)) : _world.EsiStatus.Problem;

    public static string TextOf(SourceStatus status) => status.State switch
    {
        SourceState.Live => Strings.LogsLive,
        SourceState.Stale => Strings.LogsStale,
        SourceState.Unavailable => Strings.LogsUnavailable,
        _ => Strings.LogsOff,
    };

    public void Dispose()
    {
        _use.Dispose();
        _live.StatusChanged -= Refresh;
        _live.Ticked -= OnTicked;
        _world.StatusChanged -= Refresh;
        _signIn.Changed -= Refresh;
    }

    private void Refresh()
    {
        var items = new List<SourceItem>();
        if (_hasLogs)
        {
            items.Add(Make(TextOf(_live.Status), _live.Status, _live.Folder, _openSetup));
        }

        Add(Strings.SourceEsi, _world.EsiStatus, hideOff: true);
        Add(Strings.SourceKills, _world.KillStatus, hideOff: !_world.HasInternet);
        Add(Strings.SourceInsurgencies, _world.InsurgencyStatus, hideOff: true);
        Add(Strings.SourceWormholes, _world.WormholeStatus, hideOff: true);
        Add(Strings.SourceStorms, _world.StormStatus, hideOff: true);
        Add(Strings.SourceSignIn, _signIn.Status, hideOff: true, _openCharacters);
        Items = [.. items];
        OnPropertyChanged(string.Empty);

        void Add(string name, SourceStatus status, bool hideOff, Action? open = null)
        {
            if (status.State != SourceState.Off || !hideOff)
            {
                string text = Strings.Format(Strings.SourceSays, name, status.State switch
                {
                    SourceState.Live => Strings.SourceStateLive,
                    SourceState.Stale => Strings.SourceStateStale,
                    SourceState.Unavailable => Strings.SourceStateUnavailable,
                    _ => Strings.SourceStateOff,
                });
                items.Add(Make(status.State == SourceState.Live ? name : text, status, text, open));
            }
        }
    }

    private SourceItem Make(string text, SourceStatus status, string? about, Action? open)
    {
        string news = status.LastNews is { } time ? Strings.Format(Strings.SourceLastNews, time.UtcDateTime.ToString("t", Strings.Culture)) : "";
        string hint = string.Join('\n', new[] { about, news, status.Problem }.Where(line => !string.IsNullOrEmpty(line)));
        return new SourceItem(text, hint, IconOf(status.State), ColourOf(status.State), new RelayCommand(open ?? (() => _notify(hint.Replace("\n", " · ", StringComparison.Ordinal)))));
    }

    internal static string IconOf(SourceState state) => state switch
    {
        SourceState.Live => Icons.SourceLive,
        SourceState.Stale => Icons.SourceStale,
        SourceState.Unavailable => Icons.SourceUnavailable,
        _ => Icons.SourceOff,
    };

    private static SKColor ColourOf(SourceState state) => state switch
    {
        SourceState.Live => new(0xFF4CC76A),
        SourceState.Stale => new(0xFFFFA62B),
        SourceState.Unavailable => new(0xFFFF4B4B),
        _ => new(0xFF909AA6),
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

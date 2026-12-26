using System.Diagnostics;
using SMTx.App.Characters;
using SMTx.App.Live;
using SMTx.Core.Sources;

namespace SMTx.App.Diagnostics;

/// <summary>Writes down when a source of data starts, stops, fails or works again. Use it on the UI thread.</summary>
internal sealed class SourceLog : IDisposable
{
    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly SignInService _signIn;
    private readonly LogPrivacy? _privacy;
    private readonly Dictionary<string, (SourceState State, string? Problem)> _before = [];
    private string? _folder;

    /// <param name="privacy">Learns the names of the player's characters, which some problems mention.</param>
    public SourceLog(LiveData live, WorldData world, SignInService signIn, LogPrivacy? privacy)
    {
        (_live, _world, _signIn, _privacy) = (live, world, signIn, privacy);
        live.CharactersChanged += Hide;
        live.StatusChanged += Look;
        world.StatusChanged += Look;
        signIn.Changed += Look;
        Hide();
        Look();
    }

    public void Dispose()
    {
        _live.CharactersChanged -= Hide;
        _live.StatusChanged -= Look;
        _world.StatusChanged -= Look;
        _signIn.Changed -= Look;
    }

    private void Hide() => _privacy?.Hide(_live.Characters.Select(character => character.Name));

    private void Look()
    {
        if (_live.Folder != _folder)
        {
            _folder = _live.Folder;
            Trace.TraceInformation(_folder is null ? "EVE's log files: no folder" : $"EVE's log files: reading {_folder}");
        }

        Look("EVE's log files", _live.Status);
        Look("ESI", _world.EsiStatus);
        Look("zKillboard", _world.KillStatus);
        Look("Insurgencies", _world.InsurgencyStatus);
        Look("Wormholes", _world.WormholeStatus);
        Look("Storms", _world.StormStatus);
        Look("Signed-in characters", _signIn.Status);
    }

    private void Look(string name, SourceStatus status)
    {
        var now = (status.State, status.Problem);
        var before = _before.GetValueOrDefault(name, (SourceState.Off, null));
        if (now == before)
        {
            return;
        }

        _before[name] = now;
        string text = $"{name}: {status.State}{(status.Problem is { } problem ? $". {problem}" : "")}";
        if (status.State == SourceState.Unavailable)
        {
            Trace.TraceWarning(text);
        }
        else
        {
            Trace.TraceInformation(text);
        }
    }
}

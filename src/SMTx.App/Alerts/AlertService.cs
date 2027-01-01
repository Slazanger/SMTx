using System.Globalization;
using SMTx.App.Live;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.World;
using SMTx.Core.Alerts;
using SMTx.Core.ClientLogs;
using SMTx.Core.Intel;
using SMTx.Core.Kills;
using SMTx.Core.Maps;

namespace SMTx.App.Alerts;

/// <summary>Shows a message on top of other windows, including a game running in a window.</summary>
public interface INotifier
{
    /// <param name="open">Called when the player clicks the message.</param>
    void Notify(string title, string text, bool isUrgent, Action open);
}

/// <summary>Turns events into sounds, messages, flashing and speech, according to the player's rules. Use it on the UI thread.</summary>
public sealed class AlertService : IDisposable
{
    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly SettingsService _settings;
    private readonly Platform _platform;
    private readonly INotifier? _notifier;
    private readonly Navigation _navigation;
    private readonly Func<SystemId, string> _nameOf;
    private readonly Func<Kill, string> _shipOf;
    private readonly Func<nint> _window;
    private readonly AlertEngine _engine = new();

    /// <param name="nameOf">A system's name in the player's language.</param>
    /// <param name="shipOf">The victim's ship, in the player's language.</param>
    /// <param name="window">The main window, for flashing. 0 if there is none.</param>
    public AlertService(
        LiveData live, WorldData world, SettingsService settings, Platform platform, INotifier? notifier, Navigation navigation, Func<SystemId, string> nameOf, Func<Kill, string> shipOf, Func<nint> window)
    {
        (_live, _world, _settings, _platform, _notifier, _navigation, _nameOf, _shipOf, _window) = (live, world, settings, platform, notifier, navigation, nameOf, shipOf, window);
        world.Killed += OnKilled;
        live.Reported += OnReported;
        live.GameEvent += OnGameEvent;
    }

    /// <summary>Raised for every alert, once its actions have been carried out.</summary>
    public event Action<Alert>? Alerted;

    /// <summary>The actions this device supports. Any others are not offered.</summary>
    public AlertActions Possible => (_platform.Sounds is null ? 0 : AlertActions.Sound) | (_notifier is null ? 0 : AlertActions.Notification)
        | (_platform.Flasher is null ? 0 : AlertActions.Flash) | (_platform.Speaker is null ? 0 : AlertActions.Speech);

    /// <summary>Whether the trigger can ever occur on this device. All except kills come from EVE's logs, which phones and browsers do not have.</summary>
    public bool CanHappen(AlertTrigger trigger) => trigger == AlertTrigger.Kill || _platform.Device.HasFlag(Capabilities.ClientLogs);

    private AlertSettings Settings => _settings.Current.Alerts;

    public void PlaySound(string sound) => _platform.Sounds?.Play(Sounds.Make(sound, Settings.Volume));

    public void Dispose()
    {
        _world.Killed -= OnKilled;
        _live.Reported -= OnReported;
        _live.GameEvent -= OnGameEvent;
    }

    private void OnReported(IntelReport report) => CarryOut(_engine.On(report, Settings.ActiveRules, Online(), _live.Now, Marked()));

    private void OnKilled(Kill kill) => CarryOut(_engine.On(kill, Settings.ActiveRules, Online(), _live.Now, Marked()));

    private HashSet<SystemId> Marked() => [.. _settings.All().Where(bookmark => bookmark.Alerts).Select(bookmark => bookmark.Id)];

    private List<AlertCharacter> Online() =>
        _live.Characters.Where(character => character.IsOnline).Select(character => (Now: character, Settings: _live.SettingsOf(character.Name))).Select(character => new AlertCharacter(
            character.Now.Name, character.Now.System, character.Settings.DangerZone ? character.Settings.DangerJumps : null,
            system => _live.JumpsBetween(character.Now.System, system), !character.Settings.Alerts)).ToList();

    private void OnGameEvent(GameLine line)
    {
        var alert = !_live.SettingsOf(line.Listener).Alerts ? null : _engine.On(line, Settings.ActiveRules, _live.Characters.FirstOrDefault(character => character.Name == line.Listener)?.System, _live.Now);
        // The mark on the map does not depend on a rule: it is there whenever the player looks.
        if (!line.IsOld && AlertEngine.TriggerOf(line) is not null)
        {
            _live.Warn(line.Listener);
        }

        CarryOut(alert);
    }

    private void CarryOut(Alert? alert)
    {
        if (alert is null)
        {
            return;
        }

        var text = AlertText.Of(alert, _nameOf, _shipOf);
        bool aloud = !Settings.Muted && Settings.Volume > 0;
        bool spoken = aloud && alert.Actions.HasFlag(AlertActions.Speech) && _platform.Speaker?.Speak(text.Speech, Settings.Volume, Strings.Culture ?? CultureInfo.CurrentUICulture) == true;

        // If speech is unavailable, a sound is better than silence.
        if (aloud && (alert.Actions.HasFlag(AlertActions.Sound) || (alert.Actions.HasFlag(AlertActions.Speech) && !spoken)))
        {
            PlaySound(alert.Sound);
        }

        if (alert.Actions.HasFlag(AlertActions.Flash) && _window() is not 0 and var window)
        {
            _platform.Flasher?.Flash(window);
        }

        if (alert.Actions.HasFlag(AlertActions.Notification))
        {
            _notifier?.Notify(text.Title, text.Text, alert.Trigger is not (AlertTrigger.Report or AlertTrigger.Kill), () => Open(alert));
        }

        Alerted?.Invoke(alert);
    }

    private SystemId? PlaceBehindPin(Alert alert) =>
        alert.Line is { } line && _live.Pinned is { } pinned && pinned != line.Listener ? _live.Characters.FirstOrDefault(character => character.Name == line.Listener)?.System : null;

    private void Open(Alert alert)
    {
        if (alert.Line is { } line)
        {
            // Only the player moves a pin, so with one set, the map goes to the character's system instead.
            if (_live.Pinned is null)
            {
                _live.Activate(line.Listener);
            }

            _live.ClearWarning(line.Listener);
        }

        if ((alert.System ?? PlaceBehindPin(alert)) is { } system)
        {
            _navigation.ShowSystem(system);
        }
    }
}

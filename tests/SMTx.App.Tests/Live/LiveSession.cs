using System.Globalization;
using SMTx.App.Alerts;
using SMTx.App.Live;
using SMTx.App.Panels;
using SMTx.App.Settings;
using SMTx.App.Tests.Overlay;
using SMTx.Core.Alerts;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.Live;

/// <summary>The app with two made-up EVE clients, whose logs it really reads.</summary>
internal sealed class LiveSession : IDisposable
{
    public LiveSession(AppSettings? settings = null, params AlertRule[] rules)
        : this(null, settings, rules)
    {
    }

    public LiveSession(FakeWeb? web, AppSettings? settings = null, params AlertRule[] rules)
        : this(web, settings, null, rules)
    {
    }

    public LiveSession(FakeWeb? web, AppSettings? settings, ITokenStore? tokens, params AlertRule[] rules)
    {
        // The app makes its own clock, so the logs have to use that one.
        var alerts = rules.Length > 0 ? new AlertSettings(Rules: rules) : null;
        App = new TestApp((settings ?? new AppSettings()) with { Alerts = alerts }, new Platform(Capabilities.ClientLogs, null, Windows, Sounds, Speaker, Flasher, null, Overlays), Notifier, web, tokens);
        Logs = new FakeLogs(App.Time);
        Local = Logs.Join("Local");
        SecondLocal = Logs.Join("Local", FakeLogs.Other, FakeLogs.OtherId);
        Intel = Logs.Join("Example Intel");
        Game = Logs.Play();
        Local.Arrive("Jita");
        SecondLocal.Arrive("Amarr");
        Windows.Now = new EveWindows(new HashSet<string> { FakeLogs.Pilot, FakeLogs.Other }, FakeLogs.Pilot);
        App.Settings.Change(s => s with { Logs = (s.Logs ?? new()) with { Folder = Logs.Folder } });
        App.Time.Advance(1.5);
    }

    public TestApp App { get; }

    public LiveData Live => App.Live;

    public FakeLogs Logs { get; }

    public FakeLog Local { get; }

    public FakeLog SecondLocal { get; }

    public FakeLog Intel { get; }

    public FakeLog Game { get; }

    public FakeWindows Windows { get; } = new();

    public FakeAlerts Sounds { get; } = new();

    public FakeSpeaker Speaker { get; } = new();

    public FakeFlasher Flasher { get; } = new();

    public FakeOverlayPlatform Overlays { get; } = new();

    public FakeNotifier Notifier { get; } = new();

    public void Say(string text, string sender = "Example Scout")
    {
        Intel.Say(sender, text);
        App.Time.Advance(1);
    }

    public void Happen(string kind, string text)
    {
        Game.Event(kind, text);
        App.Time.Advance(1);
    }

    public void Dispose()
    {
        App.Overlays!.Dispose();
        App.Shell.Dispose();
        App.Alerts.Dispose();
        Live.Dispose();
        foreach (var log in new[] { Local, SecondLocal, Intel, Game })
        {
            log.Dispose();
        }

        Logs.Dispose();
    }

    internal sealed class FakeWindows : IEveWindows
    {
        public EveWindows Now { get; set; } = new(new HashSet<string>(), null);

        public EveWindows Look() => Now;
    }

    internal sealed class FakeAlerts : ISoundPlayer
    {
        public int Played { get; private set; }

        public void Play(byte[] wav) => Played++;
    }

    internal sealed class FakeSpeaker : ISpeaker
    {
        public bool HasVoice { get; set; } = true;

        public List<string> Spoken { get; } = [];

        public bool Speak(string text, double volume, CultureInfo language)
        {
            Spoken.Add(text);
            return HasVoice;
        }
    }

    internal sealed class FakeFlasher : IWindowFlasher
    {
        public int Flashed { get; private set; }

        public void Flash(nint window) => Flashed++;
    }

    internal sealed class FakeNotifier : INotifier
    {
        public List<(string Title, string Text, bool IsUrgent, Action Open)> Shown { get; } = [];

        public void Notify(string title, string text, bool isUrgent, Action open) => Shown.Add((title, text, isUrgent, open));
    }
}

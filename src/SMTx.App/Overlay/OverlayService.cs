using System.Collections.Immutable;
using System.Diagnostics;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Settings;
using SMTx.App.Travel;
using SMTx.App.World;

namespace SMTx.App.Overlay;

/// <summary>Makes the windows of overlays.</summary>
public interface IOverlayHost
{
    IOverlayWindow Open(OverlayViewModel model);
}

public interface IOverlayWindow
{
    /// <summary>The window is gone, whoever closed it.</summary>
    event Action? Closed;

    /// <summary>Whether clicks go to the game behind. False if the system did not do what was asked.</summary>
    bool LetClicksThrough(bool through);

    void Close();
}

/// <summary>
/// The overlays that are open, and whether clicks go through them. It outlives the shell. Use it on the UI thread. Clicks never go through right after a start, and
/// there are always the panel and the menu to stop it, whether the keys work or not.
/// </summary>
public sealed class OverlayService : IDisposable
{
    /// <summary>The key of the overlay that shows whoever is active.</summary>
    public const string Active = "";

    private readonly IOverlayPlatform _platform;
    private readonly IOverlayHost _host;
    private readonly SettingsService _settings;
    private readonly Action<Action> _onUiThread;
    private readonly Func<string, OverlayViewModel> _make;
    private readonly Dictionary<string, Open> _open = [];
    private IDisposable? _hotkey;
    private bool _disposed;

    /// <param name="onUiThread">Runs something on the UI thread, soon.</param>
    public OverlayService(IOverlayPlatform platform, IOverlayHost host, MapWorkspace maps, LiveData live, WorldData world, Situation situation, TravelService travel, Navigation navigation, SettingsService settings, Action<Action> onUiThread)
    {
        (_platform, _host, _settings, _onUiThread) = (platform, host, settings, onUiThread);
        _make = key => new OverlayViewModel(key, this, maps, live, world, situation, travel, navigation, settings);
    }

    /// <summary>An overlay opened or closed, or clicks go somewhere else.</summary>
    public event Action? Changed;

    /// <summary>The system would not let clicks through.</summary>
    public event Action? Refused;

    public OverlaySupport Support => _platform.Support;

    public ImmutableArray<string> OpenKeys => [.. _open.Keys];

    public bool IsClickThrough { get; private set; }

    /// <summary>Whether the keys turn it on and off. False if another program has them, or if the system does not know such keys. Only known while an overlay is open.</summary>
    public bool HasHotkey => _hotkey is not null;

    /// <summary>The keys cannot be used although this system knows such keys.</summary>
    public bool IsHotkeyTaken => Support.Hotkey && _open.Count > 0 && _hotkey is null;

    public bool IsOpen(string key) => _open.ContainsKey(key);

    public void Toggle(string key)
    {
        if (IsOpen(key))
        {
            Close(key);
        }
        else
        {
            Show(key);
        }
    }

    public void Show(string key)
    {
        if (IsOpen(key) || _disposed)
        {
            return;
        }

        Remember(key, saved => saved with { IsOpen = true });
        Make(key);
        TakeHotkey();
        Changed?.Invoke();
    }

    public void Close(string key)
    {
        if (_open.TryGetValue(key, out var open))
        {
            open.Window.Close();
        }
    }

    /// <summary>Opens what was open when the app was closed.</summary>
    public void Restore()
    {
        foreach (string key in (_settings.Current.Overlay?.Windows ?? new Dictionary<string, SavedOverlay>()).Where(window => window.Value.IsOpen).Select(window => window.Key).ToList())
        {
            Show(key);
        }
    }

    /// <summary>Makes every window again, because their texts are read only once.</summary>
    public void Renew()
    {
        foreach (string key in OpenKeys)
        {
            Drop(key);
            Make(key);
        }

        Changed?.Invoke();
    }

    public void SetClickThrough(bool on)
    {
        // Somebody else may have let go of the keys by now.
        TakeHotkey();
        on &= Support.ClickThrough && _open.Count > 0;
        if (on == IsClickThrough)
        {
            Changed?.Invoke(); // a box that was ticked in vain goes back
            return;
        }

        bool worked = !on || _open.Values.Aggregate(true, (all, open) => open.Window.LetClicksThrough(true) & all);
        IsClickThrough = on && worked;
        if (!IsClickThrough)
        {
            // Also if only some refused, as half of them would be worse than none. A window that does not come back is made again: a new one always takes clicks.
            foreach (string key in OpenKeys.Where(key => !_open[key].Window.LetClicksThrough(false)))
            {
                Drop(key);
                Make(key);
            }
        }

        if (!worked)
        {
            Trace.TraceWarning("The system did not let clicks through an overlay.");
            Refused?.Invoke();
        }

        foreach (var open in _open.Values)
        {
            open.Model.OnClickThrough();
        }

        Changed?.Invoke();
    }

    /// <summary>Closes every window and remembers that they were open. A window that stayed would keep the app running with nothing to close it by.</summary>
    public void Dispose()
    {
        _disposed = true;
        foreach (string key in OpenKeys)
        {
            Drop(key);
        }

        LetGoOfHotkey();
    }

    internal void Remember(string key, Func<SavedOverlay, SavedOverlay> change) => _settings.Change(s =>
    {
        var overlay = s.Overlay ?? new();
        var (before, after) = (overlay.Window(key), change(overlay.Window(key)));
        return before == after ? s : s with { Overlay = overlay.With(key, after) };
    });

    private void Make(string key)
    {
        var model = _make(key);
        var window = _host.Open(model);
        var open = new Open(model, window);
        _open.Add(key, open);
        window.Closed += OnClosed;

        // Also when they do not go through: the window gets its place above the game that way.
        if (!window.LetClicksThrough(IsClickThrough) && IsClickThrough)
        {
            Trace.TraceWarning("The system did not let clicks through a new overlay.");
            SetClickThrough(false);
            Refused?.Invoke();
        }

        void OnClosed()
        {
            // Not if this service closed it to make it again, or because the app ends.
            if (_open.GetValueOrDefault(key) == open)
            {
                _open.Remove(key);
                model.Dispose();
                Remember(key, saved => saved with { IsOpen = false });
                if (_open.Count == 0)
                {
                    IsClickThrough = false;
                    LetGoOfHotkey();
                }

                Changed?.Invoke();
            }
        }
    }

    private void Drop(string key)
    {
        if (_open.Remove(key, out var open))
        {
            open.Window.Close();
            open.Model.Dispose();
        }
    }

    // Only while there is an overlay, because nobody else can use the keys meanwhile.
    private void TakeHotkey()
    {
        if (Support.Hotkey && _open.Count > 0)
        {
            _hotkey ??= _platform.TakeHotkey(() => _onUiThread(() =>
            {
                if (!_disposed)
                {
                    SetClickThrough(!IsClickThrough);
                }
            }));
        }
    }

    private void LetGoOfHotkey()
    {
        _hotkey?.Dispose();
        _hotkey = null;
    }

    private sealed record Open(OverlayViewModel Model, IOverlayWindow Window);
}

using SMTx.App.Overlay;

namespace SMTx.App.Tests.Overlay;

/// <summary>Stands in for real overlay windows.</summary>
public sealed class FakeOverlayHost : IOverlayHost
{
    public List<FakeOverlayWindow> Windows { get; } = [];

    /// <summary>What the system answers when asked to let clicks through.</summary>
    public bool CanLetThrough { get; set; } = true;

    /// <summary>Windows that are already open no longer take clicks, whatever they are told.</summary>
    public bool IsStuck { get; set; }

    public FakeOverlayWindow Only => Windows.Single(window => !window.IsClosed);

    public IOverlayWindow Open(OverlayViewModel model)
    {
        var window = new FakeOverlayWindow(this, model);
        Windows.Add(window);
        return window;
    }
}

public sealed class FakeOverlayWindow(FakeOverlayHost host, OverlayViewModel model) : IOverlayWindow
{
    public event Action? Closed;

    public OverlayViewModel Model => model;

    public bool IsThrough { get; private set; }

    public bool IsClosed { get; private set; }

    public bool LetClicksThrough(bool through)
    {
        IsThrough = (through && host.CanLetThrough) || (IsThrough && host.IsStuck);
        return IsThrough == through;
    }

    public void Close()
    {
        IsClosed = true;
        Closed?.Invoke();
    }
}

public sealed class FakeOverlayPlatform : IOverlayPlatform
{
    private Action? _pressed;

    public OverlaySupport Support { get; set; } = new(ClickThrough: true, Hotkey: true, StaysOnTop: true);

    /// <summary>Another program is using the hotkey.</summary>
    public bool IsTaken { get; set; }

    public bool IsHeld => _pressed is not null;

    public void Press() => _pressed?.Invoke();

    public bool LetClicksThrough(nint window, bool through) => true;

    public IDisposable? TakeHotkey(Action pressed)
    {
        if (IsTaken)
        {
            return null;
        }

        _pressed = pressed;
        return new Held(this);
    }

    private sealed class Held(FakeOverlayPlatform platform) : IDisposable
    {
        public void Dispose() => platform._pressed = null;
    }
}

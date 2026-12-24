using System.Collections.Immutable;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;

namespace SMTx.App.Overlay;

/// <summary>An overlay that is open or can be.</summary>
public sealed record OverlayItem(string Name, string ActionText, bool IsOpen, IRelayCommand Toggle);

/// <summary>Opens and closes overlays, says how they look, and always has a way to make them take clicks again.</summary>
public sealed class OverlaysViewModel : PanelViewModel
{
    public const string PanelId = "overlay";

    private readonly OverlayService _overlays;
    private readonly LiveData _live;
    private readonly SettingsService _settings;
    private string _shown = "";

    public OverlaysViewModel(string id, OverlayService overlays, LiveData live, SettingsService settings)
        : base(id)
    {
        (_overlays, _live, _settings) = (overlays, live, settings);
        overlays.Changed += Refresh;
        live.CharactersChanged += Refresh;
        settings.Changed += OnSettingsChanged;
        OnDispose(() =>
        {
            overlays.Changed -= Refresh;
            live.CharactersChanged -= Refresh;
            settings.Changed -= OnSettingsChanged;
        });
        Refresh();

        void OnSettingsChanged(AppSettings before)
        {
            if (before.Overlay != settings.Current.Overlay)
            {
                OnPropertyChanged(string.Empty);
            }
        }
    }

    /// <summary>The overlay of whoever is active, then one for each character.</summary>
    public ImmutableArray<OverlayItem> Items { get; private set; } = [];

    public bool CanClickThrough => _overlays.Support.ClickThrough;

    public bool HasOpen => !_overlays.OpenKeys.IsEmpty;

    public bool IsClickThrough
    {
        get => _overlays.IsClickThrough;
        set => _overlays.SetClickThrough(value);
    }

    /// <summary>How else to turn it on and off, or why the keys do not.</summary>
    public string KeysText => !CanClickThrough ? Strings.OverlayCannotThrough
        : !_overlays.Support.Hotkey ? Strings.OverlayNoKeys
        : _overlays.IsHotkeyTaken ? Strings.OverlayKeysTaken : Strings.OverlayKeys;

    public bool MayNotStayOnTop => !_overlays.Support.StaysOnTop;

    /// <summary>From 5 to 100.</summary>
    public double Ground
    {
        get => Math.Round(Look.Ground * 100);
        set => Change(Look with { Ground = value / 100 });
    }

    public double Strength
    {
        get => Math.Round(Look.Strength * 100);
        set => Change(Look with { Strength = value / 100 });
    }

    public static double Faintest => OverlaySettings.Faintest * 100;

    // A number box gives null while it is empty.
    public decimal? Jumps
    {
        get => Look.Jumps;
        set => Change(value is { } jumps ? Look with { Jumps = (int)jumps } : Look);
    }

    public static decimal MostJumps => OverlaySettings.MostJumps;

    public bool WholeRegion
    {
        get => Look.WholeRegion;
        set => Change(Look with { WholeRegion = value });
    }

    public bool NpcKills
    {
        get => Look.NpcKills;
        set => Change(Look with { NpcKills = value });
    }

    public bool NpcChange
    {
        get => Look.NpcChange;
        set => Change(Look with { NpcChange = value });
    }

    public bool Strip
    {
        get => Look.Strip;
        set => Change(Look with { Strip = value });
    }

    private OverlaySettings Look => (_settings.Current.Overlay ?? new()).Checked;

    public static PanelInfo Info(OverlayService overlays, LiveData live, SettingsService settings) => new(
        PanelId, () => Strings.PanelOverlay, Icons.Overlay, id => new OverlaysViewModel(id, overlays, live, settings), Capabilities.Overlays, SuitsSmallScreen: false);

    private void Change(OverlaySettings changed)
    {
        if (changed.Checked != Look)
        {
            _settings.Change(s => s with { Overlay = changed.Checked });
        }
    }

    private void Refresh()
    {
        // Characters move all the time, but the list stays the same, and a button must not go away while it is pressed.
        string[] keys = [OverlayService.Active, .. _live.Characters.Select(character => character.Name).Union(_overlays.OpenKeys.Where(key => key != OverlayService.Active))];
        string shown = string.Join('\n', keys.Select(key => $"{key}{_overlays.IsOpen(key)}"));
        if (shown != _shown)
        {
            _shown = shown;
            Items =
            [
                .. keys.Select(key => new OverlayItem(
                    key.Length == 0 ? Strings.OverlayOfActive : key, _overlays.IsOpen(key) ? Strings.OverlayClose : Strings.OverlayOpen, _overlays.IsOpen(key), new RelayCommand(() => _overlays.Toggle(key)))),
            ];
        }

        OnPropertyChanged(string.Empty);
    }
}

using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;

namespace SMTx.App.Overlay;

/// <summary>The appearance of all overlays.</summary>
public sealed class OverlayOptionsViewModel : PanelViewModel
{
    public const string PanelId = "overlay";

    private readonly SettingsService _settings;

    public OverlayOptionsViewModel(string id, SettingsService settings)
        : base(id)
    {
        _settings = settings;
        settings.Changed += OnSettingsChanged;
        OnDispose(() => settings.Changed -= OnSettingsChanged);

        void OnSettingsChanged(AppSettings before)
        {
            if (before.Overlay != settings.Current.Overlay)
            {
                OnPropertyChanged(string.Empty);
            }
        }
    }

    public static PanelInfo Info(SettingsService settings) => new(
        PanelId, () => Strings.PanelOverlay, Icons.Overlay, id => new OverlayOptionsViewModel(id, settings), Capabilities.Overlays, SuitsSmallScreen: false);

    /// <summary>The opacity of the background, from 5 to 100.</summary>
    public double Background
    {
        get => Math.Round(Look.Background * 100);
        set => Change(Look with { Background = value / 100 });
    }

    public double Strength
    {
        get => Math.Round(Look.Strength * 100);
        set => Change(Look with { Strength = value / 100 });
    }

    public static double Faintest => OverlaySettings.Faintest * 100;

    // A number box returns null while it is empty.
    public decimal? Jumps
    {
        get => Look.Jumps;
        set => Change(value is { } jumps ? Look with { Jumps = (int)jumps } : Look);
    }

    public static decimal MaxJumps => OverlaySettings.MaxJumps;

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

    private OverlaySettings Look => _settings.Current.Overlay.Checked;

    private void Change(OverlaySettings changed)
    {
        if (changed.Checked != Look)
        {
            _settings.Change(s => s with { Overlay = changed.Checked });
        }
    }
}

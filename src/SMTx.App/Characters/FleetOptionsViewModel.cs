using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;

namespace SMTx.App.Characters;

/// <summary>How the fleet is shown on the map.</summary>
public sealed class FleetOptionsViewModel : PanelViewModel
{
    public const string PanelId = "fleet";

    private readonly SettingsService _settings;

    public FleetOptionsViewModel(string id, SettingsService settings)
        : base(id)
    {
        _settings = settings;
        settings.Changed += OnSettingsChanged;
        OnDispose(() => settings.Changed -= OnSettingsChanged);

        void OnSettingsChanged(AppSettings before)
        {
            if (before.Fleet != settings.Current.Fleet || before.Layers.Fleet != settings.Current.Layers.Fleet)
            {
                OnPropertyChanged(string.Empty);
            }
        }
    }

    public static PanelInfo Info(SettingsService settings) => new(
        PanelId, () => Strings.PanelFleet, Icons.Fleet, id => new FleetOptionsViewModel(id, settings));

    public bool OnMap
    {
        get => _settings.Current.Layers.Fleet;
        set => _settings.ChangeLayers(layers => layers with { Fleet = value });
    }

    public bool Ships
    {
        get => Look.Ships;
        set => Change(Look with { Ships = value });
    }

    // A number box gives null when it is empty.
    public decimal? Names
    {
        get => Look.Names;
        set
        {
            if (value is { } names)
            {
                Change(Look with { Names = (int)Math.Clamp(names, FleetSettings.FewestNames, FleetSettings.MostNames) });
            }
        }
    }

    public static decimal FewestNames => FleetSettings.FewestNames;

    public static decimal MostNames => FleetSettings.MostNames;

    private FleetSettings Look => _settings.Current.Fleet;

    private void Change(FleetSettings look)
    {
        if (look != Look)
        {
            _settings.Change(s => s with { Fleet = look });
        }
    }
}

using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;

namespace SMTx.App.World;

/// <summary>Which fights over sovereignty are listed, and how maps show owners.</summary>
public sealed class SovereigntyOptionsViewModel : PanelViewModel
{
    public const string PanelId = "sovereignty";

    private readonly SettingsService _settings;

    public SovereigntyOptionsViewModel(string id, SettingsService settings)
        : base(id)
    {
        _settings = settings;
        settings.Changed += OnSettingsChanged;
        OnDispose(() => settings.Changed -= OnSettingsChanged);

        void OnSettingsChanged(AppSettings before)
        {
            if (before.World != settings.Current.World || before.Sovereignty != settings.Current.Sovereignty)
            {
                OnPropertyChanged(string.Empty);
            }
        }
    }

    public static PanelInfo Info(SettingsService settings) => new(
        PanelId, () => Strings.PanelSovereignty, Icons.Sovereignty, id => new SovereigntyOptionsViewModel(id, settings));

    /// <summary>Lists the fights of the region on the map only.</summary>
    public bool IsRegionOnly
    {
        get => _settings.Current.World?.FightsInRegion == true;
        set
        {
            if (value != IsRegionOnly)
            {
                _settings.Change(s => s with { World = (s.World ?? new()) with { FightsInRegion = value } });
            }
        }
    }

    /// <summary>Maps show only the systems of alliances where they show owners.</summary>
    public bool HidesNpcOwners
    {
        get => _settings.Current.Sovereignty?.HidesNpcOwners == true;
        set
        {
            if (value != HidesNpcOwners)
            {
                _settings.Change(s => s with { Sovereignty = (s.Sovereignty ?? new()) with { HidesNpcOwners = value } });
            }
        }
    }

    public string PlayerSovHint { get; } = Strings.Format(Strings.OnlyPlayerSovHint, Strings.GroundOwner);
}

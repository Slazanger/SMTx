using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;

namespace SMTx.App.World;

/// <summary>Which sov campaigns are listed, and how maps show owners.</summary>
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

    /// <summary>Lists only the campaigns in the region on the map.</summary>
    public bool IsRegionOnly
    {
        get => _settings.Current.World.FightsInRegion;
        set
        {
            if (value != IsRegionOnly)
            {
                _settings.Change(s => s with { World = s.World with { FightsInRegion = value } });
            }
        }
    }

    /// <summary>Where maps show owners, they show only systems held by alliances.</summary>
    public bool HidesNpcOwners
    {
        get => _settings.Current.Sovereignty.HidesNpcOwners;
        set
        {
            if (value != HidesNpcOwners)
            {
                _settings.Change(s => s with { Sovereignty = s.Sovereignty with { HidesNpcOwners = value } });
            }
        }
    }

    public string PlayerSovHint { get; } = Strings.Format(Strings.OnlyPlayerSovHint, Strings.BackgroundOwner);
}

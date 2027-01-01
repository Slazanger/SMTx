using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Maps;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>Who holds the region on the map, and the sov campaigns: a summary, and a tab for each.</summary>
public sealed partial class SovereigntyViewModel : PanelViewModel
{
    public const string PanelId = "sovereignty";

    private const int SecondsBetweenChecks = 10;

    private readonly WorldData _world;
    private readonly MapWorkspace _maps;
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;
    private RegionId? _region;
    private int _untilCheck;

    public SovereigntyViewModel(string id, LiveData live, WorldData world, LiveSituation situation, MapWorkspace maps, Navigation navigation, SettingsService settings, ISystemServices services)
        : base(id)
    {
        (_world, _maps, _navigation, _settings) = (world, maps, navigation, settings);
        Owners = new(world, situation, maps, navigation, settings, services);
        Timers = new(world, situation, maps, navigation, settings);
        situation.StandingsChanged += Refresh;
        world.Changed += OnWorldChanged;
        live.Ticked += OnTicked;
        settings.Changed += OnSettingsChanged;
        maps.OwnerHighlighted += OnOwnerHighlighted;
        OnDispose(() =>
        {
            situation.StandingsChanged -= Refresh;
            world.Changed -= OnWorldChanged;
            live.Ticked -= OnTicked;
            settings.Changed -= OnSettingsChanged;
            maps.OwnerHighlighted -= OnOwnerHighlighted;
            Owners.EndHighlight();
        });

        void OnOwnerHighlighted(bool show)
        {
            if (IsShown)
            {
                Owners.ForgetOther();
            }
        }

        void OnWorldChanged(WorldParts parts)
        {
            if ((parts & (WorldParts.Campaigns | WorldParts.Sovereignty | WorldParts.Names)) != 0)
            {
                Refresh();
            }
        }

        void OnSettingsChanged(AppSettings before)
        {
            if (before.World.FightsInRegion != settings.Current.World.FightsInRegion)
            {
                Timers.NotifyRegionChanged();
                Refresh();
            }
        }

        void OnTicked()
        {
            if (--_untilCheck <= 0 || RegionInView != _region)
            {
                Refresh();
            }
            else if (IsShown)
            {
                Timers.UpdateTime();
            }
        }
    }

    public static PanelInfo Info(AppServices app) => new(
        PanelId, () => Strings.PanelSovereignty, Icons.Sovereignty, id => new SovereigntyViewModel(id, app.Live, app.World, app.Situation, app.Maps, app.Navigation, app.Settings, app.System));

    public SovereigntyOwners Owners { get; }

    public SovereigntyTimers Timers { get; }

    /// <summary>The visible tab. All tabs are always kept up to date, so switching requests nothing.</summary>
    public SovereigntyTab Tab
    {
        get => Saved.Tab;
        set
        {
            if (value != Tab)
            {
                _settings.Change(s => s with { Sovereignty = Saved with { Tab = value } });
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsOverview));
                OnPropertyChanged(nameof(IsOwnership));
                OnPropertyChanged(nameof(IsTimers));
            }
        }
    }

    // For the three tab buttons. A button that is released changes nothing: the one that is pressed does.
    public bool IsOverview
    {
        get => Tab == SovereigntyTab.Overview;
        set => Tab = value ? SovereigntyTab.Overview : Tab;
    }

    public bool IsOwnership
    {
        get => Tab == SovereigntyTab.Ownership;
        set => Tab = value ? SovereigntyTab.Ownership : Tab;
    }

    public bool IsTimers
    {
        get => Tab == SovereigntyTab.Timers;
        set => Tab = value ? SovereigntyTab.Timers : Tab;
    }

    private SovereigntySettings Saved => _settings.Current.Sovereignty;

    private RegionId? RegionInView => _maps.Map(_maps.Active) is var map ? map.Scene.Region ?? map.RegionInView : null;

    protected override void OnShown()
    {
        Refresh();
        Owners.Show();
    }

    // With the panel hidden, nobody could tell why an owner is highlighted, or change it.
    protected override void OnHidden() => Owners.EndHighlight();

    protected override IDisposable? Lease() => _world.Use(WorldParts.Campaigns | WorldParts.Sovereignty | WorldParts.Standings);

    [RelayCommand]
    private void OpenOptions() => _navigation.ShowOptions(SovereigntyOptionsViewModel.PanelId);

    [RelayCommand]
    private void ShowOwnership() => Tab = SovereigntyTab.Ownership;

    /// <summary>Shows all timers, so it clears any filters that the player may have forgotten.</summary>
    [RelayCommand]
    private void ShowTimers()
    {
        Timers.ForgetFilters();
        Tab = SovereigntyTab.Timers;
    }

    private void Refresh()
    {
        _untilCheck = SecondsBetweenChecks;
        if (!IsShown)
        {
            return;
        }

        _region = RegionInView;
        Timers.Refresh(_region);
        Owners.Refresh(_region);
    }
}

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Alerts;
using SMTx.App.Characters;
using SMTx.App.Details;
using SMTx.App.Find;
using SMTx.App.GameLog;
using SMTx.App.Intel;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Preferences;
using SMTx.App.Regions;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Setup;
using SMTx.App.Travel;
using SMTx.App.World;
using SMTx.Map;

namespace SMTx.App.Shell;

public sealed record PanelMenuItem(string Name, string Icon, IRelayCommand Show);

/// <summary>The window around the panels: menus, the find box and messages. Made again when the language changes.</summary>
public sealed partial class ShellViewModel : ObservableObject, IDisposable
{
    private readonly SettingsService _settings;
    private readonly SystemActions _actions;

    public ShellViewModel(MapWorkspace maps, LiveData live, WorldData world, Situation situation, AlertService alerts, SignInService signIn, TravelService travel, Navigation navigation, SettingsService settings, ISystemServices services, Platform platform)
    {
        _settings = settings;
        Navigation = navigation;
        bool hasLogs = platform.Device.HasFlag(Capabilities.ClientLogs);
        Sources = new SourcesViewModel(live, world, signIn, hasLogs, OpenSetup, () => navigation.ShowPanel(CharactersViewModel.PanelId), text => Notice = text);
        Rewind = new RewindViewModel(situation, live);
        var actions = _actions = new SystemActions(maps, travel, navigation, settings, services, text => Notice = text);
        Panels = new PanelSet(
            [
                MapViewModel.Info(maps, live, world, situation, actions, hasLogs),
                RegionsViewModel.Info(maps, navigation),
                DetailsViewModel.Info(maps, live, world, situation, travel, navigation, settings, actions),
                IntelViewModel.Info(live, world, situation, maps, navigation, settings, services),
                KillsViewModel.Info(live, world, situation, maps, navigation, settings, services),
                SovereigntyViewModel.Info(live, world, situation, maps, navigation, settings, services),
                ConflictsViewModel.Info(world, maps, navigation),
                BookmarksViewModel.Info(live, maps, navigation, settings),
                RouteViewModel.Info(travel, live, maps, navigation, actions),
                ConnectionsViewModel.Info(travel, live, world, maps, navigation, actions),
                JumpsViewModel.Info(travel, maps, navigation, actions),
                CharactersViewModel.Info(live, world, signIn, maps, navigation, settings, services),
                GameLogViewModel.Info(live, settings),
                AlertsViewModel.Info(alerts, settings),
                SetupViewModel.Info(live, settings, services),
                PreferencesViewModel.Info(settings, hasLogs),
            ],
            platform.Device);
        NeedsSetup = hasLogs && settings.Current.Logs?.IsSetUp != true;
        PanelMenu = [.. Panels.Available.Select(panel => new PanelMenuItem(panel.Name(), panel.Icon, new RelayCommand(() => navigation.ShowPanel(panel.Id))))];
        Find = new FindViewModel(maps, navigation,
        [
            new(Strings.UseSchematic, () => SwitchLayout(LayoutKind.Schematic)),
            new(Strings.UseGeographic, () => SwitchLayout(LayoutKind.Geographic)),
            new(Strings.ShowAll, () => maps.Map(maps.Active).ShowAll()),
            .. PanelMenu.Select(panel => new AppCommand(panel.Name, () => panel.Show.Execute(null))),
            .. World.Lenses.Kinds.Select(kind => new AppCommand(Strings.Format(Strings.ShowLens, kind.Name), () => SwitchLens(kind.Value))),
            new(Strings.ClearRoute, () => travel.Routes.Clear()),
            new(Strings.Rewind, () => Rewind.ToggleCommand.Execute(null)),
            new(Strings.NewMap, NewMap),
            new(Strings.FullScreen, ToggleFullScreen),
            new(Strings.LargerText, LargerText),
            new(Strings.SmallerText, SmallerText),
            new(Strings.NormalText, NormalText),
            new(Strings.ResetLayout, ResetLayout),
        ]);

        void SwitchLens(LensKind kind)
        {
            if (Panels.Find(maps.Active)?.Content is MapViewModel map)
            {
                map.Lens = map.LensChoices.First(choice => choice.Value == kind);
            }
        }

        void SwitchLayout(LayoutKind kind)
        {
            // Through the panel, so that its buttons follow.
            if (Panels.Find(maps.Active)?.Content is MapViewModel map)
            {
                map.IsSchematic = kind == LayoutKind.Schematic;
            }
        }
    }

    /// <summary>Put every panel back where it was in a new installation.</summary>
    public event Action? LayoutResetRequested;

    /// <summary>Remember where every panel is now.</summary>
    public event Action? LayoutSaveRequested;

    /// <summary>Open one more panel of a kind.</summary>
    public event Action<string>? AnotherPanelRequested;

    public PanelSet Panels { get; }

    public Navigation Navigation { get; }

    public FindViewModel Find { get; }

    /// <summary>The last hour, to look at again.</summary>
    public RewindViewModel Rewind { get; }

    /// <summary>How the sources of live data are doing.</summary>
    public SourcesViewModel Sources { get; }

    public IReadOnlyList<PanelMenuItem> PanelMenu { get; }

    /// <summary>Nobody has chosen the logs and channels yet.</summary>
    [ObservableProperty]
    public partial bool NeedsSetup { get; private set; }

    [ObservableProperty]
    public partial bool IsFullScreen { get; set; }

    /// <summary>Something the player should know, until dismissed.</summary>
    [ObservableProperty]
    public partial string? Notice { get; set; }

    public SavedLayout? Layout
    {
        get => _settings.Current.Layout;
        set => _settings.Change(s => s with { Layout = value });
    }

    public void SaveLayout() => LayoutSaveRequested?.Invoke();

    /// <summary>Lets go of everything that outlives this shell.</summary>
    public void Dispose()
    {
        Panels.Dispose();
        Sources.Dispose();
        Rewind.Dispose();
        _actions.Dispose();
    }

    [RelayCommand]
    private void NewMap() => AnotherPanelRequested?.Invoke(MapWorkspace.PanelId);

    [RelayCommand]
    private void ResetLayout() => LayoutResetRequested?.Invoke();

    [RelayCommand]
    private void ToggleFullScreen() => IsFullScreen = !IsFullScreen;

    [RelayCommand]
    private void LargerText() => _settings.Change(s => s with { TextSize = TextSizeSteps.Next(s.TextSize, larger: true) });

    [RelayCommand]
    private void SmallerText() => _settings.Change(s => s with { TextSize = TextSizeSteps.Next(s.TextSize, larger: false) });

    [RelayCommand]
    private void NormalText() => _settings.Change(s => s with { TextSize = 1 });

    /// <summary>Opens the setup, where the player also finds it later.</summary>
    [RelayCommand]
    private void OpenSetup()
    {
        SkipSetup();
        Navigation.ShowPanel(SetupViewModel.PanelId);
    }

    [RelayCommand]
    private void SkipSetup()
    {
        NeedsSetup = false;
        _settings.Change(s => s with { Logs = (s.Logs ?? new()) with { IsSetUp = true } });
    }

    [RelayCommand]
    private void DismissNotice() => Notice = null;
}

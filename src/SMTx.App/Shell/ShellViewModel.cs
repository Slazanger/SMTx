using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.About;
using SMTx.App.Alerts;
using SMTx.App.Characters;
using SMTx.App.Companion;
using SMTx.App.Details;
using SMTx.App.Diagnostics;
using SMTx.App.Find;
using SMTx.App.GameLog;
using SMTx.App.Intel;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Options;
using SMTx.App.Overlay;
using SMTx.App.Panels;
using SMTx.App.Regions;
using SMTx.App.Resources;
using SMTx.App.Scans;
using SMTx.App.Settings;
using SMTx.App.Setup;
using SMTx.App.Sharing;
using SMTx.App.Travel;
using SMTx.App.Updates;
using SMTx.App.Workspaces;
using SMTx.App.World;
using SMTx.Map;

namespace SMTx.App.Shell;

public sealed record PanelMenuItem(string Name, string Icon, IRelayCommand Show);

/// <summary>The window around the panels: menus, the search box and messages. Created again when the language changes.</summary>
public sealed partial class ShellViewModel : ObservableObject, IDisposable
{
    private readonly SettingsService _settings;
    private readonly SystemActions _actions;
    private readonly CharacterList _characters;
    private readonly SignInViewModel _signIn;
    private readonly OverlayService? _overlays;
    private bool _saidTaken;

    /// <param name="updates">Separate from the services, because it is created before them and ends after them.</param>
    public ShellViewModel(AppServices app, UpdateService updates)
    {
        var (maps, live, world, situation, travel, scans) = (app.Maps, app.Live, app.World, app.Situation, app.Travel, app.Scans);
        var (alerts, signIn, overlays) = (app.Alerts, app.SignIn, app.Overlays);
        var (navigation, settings, services, platform) = (app.Navigation, app.Settings, app.System, app.Platform);
        (_settings, _overlays) = (settings, overlays);
        Navigation = navigation;
        Update = new UpdateViewModel(updates, services);
        bool hasLogs = platform.Device.HasFlag(Capabilities.ClientLogs);
        IsCompanion = platform.IsCompanion;
        Rewind = new RewindViewModel(situation, live);
        Workspaces = new WorkspaceViewModel(settings, maps, SaveLayout, () => LayoutLoadRequested?.Invoke());
        WorkspaceBar = new WorkspaceBarViewModel(Workspaces, navigation);
        Switch = new CharacterSwitchViewModel(live, maps, settings, navigation);
        var actions = _actions = new SystemActions(maps, live, travel, navigation, settings, services, text => Notice = text);
        _characters = new CharacterList(live, world, situation, signIn, travel, overlays, maps, navigation, settings, actions);
        Active = new ActiveCharacterViewModel(_characters, Switch, live, navigation);
        Sources = new SourcesViewModel(live, world, signIn, _characters, hasLogs, OpenSetup, () => navigation.ShowCharacters(), () => navigation.ShowCharacters(CharacterWindowViewModel.SignInPage), text => Notice = text);
        _signIn = new SignInViewModel(signIn, settings, services);
        Characters = new CharacterWindowViewModel(_characters, _signIn, live, world, travel.Routes, navigation, settings);
        var device = platform.Device | (overlays is null ? Capabilities.None : Capabilities.Overlays) | (IsCompanion ? Capabilities.None : Capabilities.Docking);
        Panels = new PanelSet(
            [
                MapViewModel.Info(app, actions, hasLogs || IsCompanion),
                RegionsViewModel.Info(app, Switch),
                DetailsViewModel.Info(app, actions, Switch),
                IntelViewModel.Info(app, actions),
                KillsViewModel.Info(app, actions),
                CampsViewModel.Info(app, actions),
                SovereigntyViewModel.Info(app),
                ConflictsViewModel.Info(app, actions),
                BookmarksViewModel.Info(app),
                RouteViewModel.Info(app, actions),
                ConnectionsViewModel.Info(app, actions),
                JumpsViewModel.Info(app, actions),
                FleetViewModel.Info(app),
                HubsViewModel.Info(app, actions),
                SignaturesViewModel.Info(app, actions),
                GameLogViewModel.Info(app, actions),
                .. overlays is null ? Array.Empty<PanelInfo>() : [OverlaysViewModel.Info(overlays, live, navigation)],
            ],
            device,
            IsCompanion);
        Options = new OptionsViewModel(
            new PanelSet(
                [
                    GeneralOptionsViewModel.Info(settings, platform, Update),
                    MapOptionsViewModel.Info(settings, platform),
                    WorkspaceOptionsViewModel.Info(Workspaces, Panels, platform),
                    AppearanceOptionsViewModel.Info(settings, maps),
                    CharacterOptionsViewModel.Info(Switch, settings, platform),
                    AlertsViewModel.Info(alerts, settings),
                    SetupViewModel.Info(live, settings, services),
                    KillOptionsViewModel.Info(settings),
                    SovereigntyOptionsViewModel.Info(settings),
                    ConnectionOptionsViewModel.Info(travel.Routes),
                    FleetOptionsViewModel.Info(settings),
                    GameLogOptionsViewModel.Info(settings),
                    OverlayOptionsViewModel.Info(settings),
                    SharingViewModel.Info(app),
                    .. platform.Log is { } log ? [AppLogViewModel.Info(log, live, updates.Version, services)] : Array.Empty<PanelInfo>(),
                    AboutViewModel.Info(updates.Version, services, platform.Log is null ? null : () => navigation.ShowOptions(AppLogViewModel.PanelId)),
                    LicencesViewModel.Info(),
                ],
                device,
                IsCompanion),
            navigation);
        Companion = IsCompanion ? new CompanionViewModel(this) : null;
        NeedsSetup = hasLogs && !settings.Current.Logs.IsSetUp;
        PanelMenu = [.. Panels.Available.Select(panel => new PanelMenuItem(panel.Name(), panel.Icon, new RelayCommand(() => navigation.ShowPanel(panel.Id))))];
        Find = new FindViewModel(maps, navigation, () =>
        [
            // A region map or warzone has only one layout.
            .. !maps.Map(maps.Active).Scene.Part.IsWhole ? Array.Empty<AppCommand>() :
            [
                new(Strings.UseSchematic, () => SwitchLayout(LayoutKind.Schematic)),
                new(Strings.UseGeographic, () => SwitchLayout(LayoutKind.Geographic)),
            ],
            new(Strings.ShowAll, () =>
            {
                maps.ShowOnly(maps.Active, default);
                maps.Map(maps.Active).ShowAll();
            }),
            .. MapViewModel.Warzones.Select(zone => new AppCommand($"{Strings.Frontlines}: {zone.Name}", () =>
            {
                maps.ShowOnly(maps.Active, zone.Value);
                navigation.ShowPanel(maps.Active);
            })),
            .. IsCompanion ? Array.Empty<AppCommand>() : Workspaces.Choices.Where(choice => choice != Workspaces.Current).Select(choice => new AppCommand($"{Strings.Workspace}: {choice.Name}", () => Workspaces.Current = choice)),
            .. PanelMenu.Select(panel => new AppCommand(panel.Name, () => panel.Show.Execute(null))),
            .. Options.Tabs.Select(tab => new AppCommand($"{Strings.Options}: {tab.Name}", () => navigation.ShowOptions(tab.Id))),
            new(Strings.ManageCharacters, OpenCharacters),
            .. World.ValueCalculator.Kinds.Select(kind => new AppCommand(Strings.Format(Strings.ShowValue, kind.Name), () => SwitchValue(kind.Value))),
            .. (settings.Current.Views ?? []).Select(view => new AppCommand(Strings.Format(Strings.ShowValue, view.Name), () => SwitchView(view))),
            .. World.ValueCalculator.Backgrounds.Select(background => new AppCommand(Strings.Format(Strings.ShowBackground, background.Name), () => SwitchBackground(background.Value))),
            .. navigation.Selected is null ? Array.Empty<AppCommand>() :
            [
                new($"{actions.DestinationText}: {actions.Name}", () => actions.SetDestinationCommand.Execute(null)),
                new($"{actions.WaypointText}: {actions.Name}", () => actions.AddWaypointCommand.Execute(null)),
                .. actions.HasSeveral ? [new($"{Strings.ChooseCharacters}: {actions.Name}", () => actions.ChooseCharactersCommand.Execute(null))] : Array.Empty<AppCommand>(),
            ],
            .. Switch.Choices.Where(choice => !choice.IsActive).Select(choice => new AppCommand(Strings.Format(Strings.SwitchTo, choice.Name), () => choice.PickCommand.Execute(null))),
            .. !Switch.HasActive ? Array.Empty<AppCommand>() : [new(Switch.HasPin ? Strings.Unpin : Switch.PinText, () => Switch.HasPin = !Switch.HasPin)],
            new(Strings.PasteClipboard, () => _ = scans.PasteAsync()),
            new(actions.ClearText, () => travel.Routes.Clear()),
            new(Strings.Rewind, () => Rewind.ToggleCommand.Execute(null)),
            .. overlays is null ? Array.Empty<AppCommand>() : [new(Strings.OverlayToggle, ToggleOverlay), new(Strings.OverlayThrough, ToggleClickThrough)],
            .. IsCompanion ? Array.Empty<AppCommand>() : [new(Strings.NewMap, NewMap), new(Strings.FullScreen, ToggleFullScreen)],
            new(Strings.LargerText, LargerText),
            new(Strings.SmallerText, SmallerText),
            new(Strings.NormalText, NormalText),
            .. IsCompanion ? Array.Empty<AppCommand>() : [new(Strings.ResetLayout, ResetLayout), new(Strings.Quit, Quit)],
        ]);

        if (overlays is not null)
        {
            overlays.Changed += OnOverlaysChanged;
            overlays.Refused += OnRefused;
        }

        void SwitchValue(ValueKind kind)
        {
            if (Panels.Find(maps.Active)?.Content is MapViewModel map)
            {
                map.Value = map.ValueChoices.First(choice => choice.Value == kind);
            }
        }

        void SwitchBackground(BackgroundKind kind)
        {
            if (Panels.Find(maps.Active)?.Content is MapViewModel map)
            {
                map.Background = map.BackgroundChoices.First(choice => choice.Value == kind);
            }
        }

        void SwitchView(SavedView view)
        {
            if (Panels.Find(maps.Active)?.Content is MapViewModel map)
            {
                map.Show(view);
            }
        }

        void SwitchLayout(LayoutKind kind)
        {
            // Done through the panel, so that its buttons update too.
            if (Panels.Find(maps.Active)?.Content is MapViewModel map)
            {
                map.IsSchematic = kind == LayoutKind.Schematic;
            }
        }
    }

    /// <summary>Return every panel to its place in the workspace.</summary>
    public event Action? LayoutResetRequested;

    /// <summary>Remember where every panel is now.</summary>
    public event Action? LayoutSaveRequested;

    /// <summary>Place every panel according to <see cref="Layout"/>.</summary>
    public event Action? LayoutLoadRequested;

    /// <summary>Quit the app.</summary>
    public event Action? QuitRequested;

    /// <summary>Open another panel of a given kind.</summary>
    public event Action<string>? AnotherPanelRequested;

    /// <summary>This is a phone, a tablet or a browser, with fixed layouts.</summary>
    public bool IsCompanion { get; }

    /// <summary>The contents of the fixed layouts. Null with docking.</summary>
    public CompanionViewModel? Companion { get; }

    public PanelSet Panels { get; }

    /// <summary>The player's options, in a window of their own.</summary>
    public OptionsViewModel Options { get; }

    /// <summary>Everything about the characters, in a window of its own.</summary>
    public CharacterWindowViewModel Characters { get; }

    public Navigation Navigation { get; }

    public FindViewModel Find { get; }

    /// <summary>A newer version of the app.</summary>
    public UpdateViewModel Update { get; }

    /// <summary>Looks back at the last hour.</summary>
    public RewindViewModel Rewind { get; }

    /// <summary>The player's current activity, which determines the panels and layers.</summary>
    public WorkspaceViewModel Workspaces { get; }

    /// <summary>A quick way to choose and save workspaces.</summary>
    public WorkspaceBarViewModel WorkspaceBar { get; }

    /// <summary>The active character, and the most common actions for them.</summary>
    public ActiveCharacterViewModel Active { get; }

    /// <summary>Shows which character is active.</summary>
    public CharacterSwitchViewModel Switch { get; }

    /// <summary>The status of the data sources.</summary>
    public SourcesViewModel Sources { get; }

    public IReadOnlyList<PanelMenuItem> PanelMenu { get; }

    /// <summary>The logs and channels have not been set up yet.</summary>
    [ObservableProperty]
    public partial bool NeedsSetup { get; private set; }

    [ObservableProperty]
    public partial bool IsFullScreen { get; set; }

    /// <summary>A message for the player, shown until dismissed.</summary>
    [ObservableProperty]
    public partial string? Notice { get; set; }

    public bool HasOverlays => _overlays is not null;

    /// <summary>The overlay of the active character is open.</summary>
    public bool IsOverlayOpen => _overlays?.IsOpen(OverlayService.Active) == true;

    public bool CanClickThrough => _overlays is { Support.ClickThrough: true, OpenKeys.IsEmpty: false };

    public bool IsClickThrough => _overlays?.IsClickThrough == true;

    public SavedLayout? Layout
    {
        get => _settings.Current.Layout;
        set => _settings.Change(s => s with { Layout = value });
    }

    /// <summary>This workspace's default layout. Null for that of a new installation.</summary>
    public SavedLayout? DefaultLayout => Workspaces.DefaultLayout;

    public void SaveLayout() => LayoutSaveRequested?.Invoke();

    /// <summary>Releases everything that outlives this shell.</summary>
    public void Dispose()
    {
        Companion?.Dispose();
        Panels.Dispose();
        Options.Dispose();
        Characters.Dispose();
        _signIn.Dispose();
        Sources.Dispose();
        Active.Dispose();
        _characters.Dispose();
        Rewind.Dispose();
        WorkspaceBar.Dispose();
        Workspaces.Dispose();
        Switch.Dispose();
        Update.Dispose();
        _actions.Dispose();
        if (_overlays is not null)
        {
            _overlays.Changed -= OnOverlaysChanged;
            _overlays.Refused -= OnRefused;
        }
    }

    [RelayCommand]
    private void ToggleOverlay() => _overlays?.Toggle(OverlayService.Active);

    [RelayCommand]
    private void ToggleClickThrough() => _overlays?.SetClickThrough(!IsClickThrough);

    private void OnRefused() => Notice = Strings.OverlayRefused;

    private void OnOverlaysChanged()
    {
        // Saying this once is enough. The panel always shows it.
        if (!_saidTaken && _overlays!.IsHotkeyTaken)
        {
            _saidTaken = true;
            Notice = Strings.OverlayKeysTaken;
        }

        OnPropertyChanged(nameof(IsOverlayOpen));
        OnPropertyChanged(nameof(CanClickThrough));
        OnPropertyChanged(nameof(IsClickThrough));
    }

    [RelayCommand]
    private void NewMap() => AnotherPanelRequested?.Invoke(MapWorkspace.PanelId);

    [RelayCommand]
    private void ResetLayout() => LayoutResetRequested?.Invoke();

    [RelayCommand]
    private void Quit() => QuitRequested?.Invoke();

    [RelayCommand]
    private void ToggleFullScreen() => IsFullScreen = !IsFullScreen;

    [RelayCommand]
    private void LargerText() => _settings.Change(s => s with { TextSize = TextSizeSteps.Next(s.TextSize, larger: true) });

    [RelayCommand]
    private void SmallerText() => _settings.Change(s => s with { TextSize = TextSizeSteps.Next(s.TextSize, larger: false) });

    [RelayCommand]
    private void NormalText() => _settings.Change(s => s with { TextSize = 1 });

    /// <summary>Opens the setup in the same place where the player can find it later.</summary>
    [RelayCommand]
    private void OpenSetup()
    {
        SkipSetup();
        Navigation.ShowOptions(SetupViewModel.PanelId);
    }

    [RelayCommand]
    private void OpenOptions() => Navigation.ShowOptions();

    [RelayCommand]
    private void OpenCharacters() => Navigation.ShowCharacters();

    [RelayCommand]
    private void SkipSetup()
    {
        NeedsSetup = false;
        _settings.Change(s => s with { Logs = s.Logs with { IsSetUp = true } });
    }

    [RelayCommand]
    private void DismissNotice() => Notice = null;
}

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Details;
using SMTx.App.Find;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Preferences;
using SMTx.App.Regions;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Map;

namespace SMTx.App.Shell;

public sealed record PanelMenuItem(string Name, string Icon, IRelayCommand Show);

/// <summary>The window around the panels: menus, the find box and messages. Made again when the language changes.</summary>
public sealed partial class ShellViewModel : ObservableObject, IDisposable
{
    private readonly SettingsService _settings;
    private readonly SystemActions _actions;

    public ShellViewModel(MapWorkspace maps, Navigation navigation, SettingsService settings, ISystemServices services, Capabilities device)
    {
        _settings = settings;
        Navigation = navigation;
        var actions = _actions = new SystemActions(maps, navigation, services, text => Notice = text);
        Panels = new PanelSet(
            [
                MapViewModel.Info(maps, actions),
                RegionsViewModel.Info(maps, navigation),
                DetailsViewModel.Info(maps, navigation, settings, actions),
                PreferencesViewModel.Info(settings),
            ],
            device);
        PanelMenu = [.. Panels.Available.Select(panel => new PanelMenuItem(panel.Name(), panel.Icon, new RelayCommand(() => navigation.ShowPanel(panel.Id))))];
        Find = new FindViewModel(maps, navigation,
        [
            new(Strings.UseSchematic, () => SwitchLayout(LayoutKind.Schematic)),
            new(Strings.UseGeographic, () => SwitchLayout(LayoutKind.Geographic)),
            new(Strings.ShowAll, () => maps.Map(maps.Active).ShowAll()),
            .. PanelMenu.Select(panel => new AppCommand(panel.Name, () => panel.Show.Execute(null))),
            new(Strings.NewMap, NewMap),
            new(Strings.FullScreen, ToggleFullScreen),
            new(Strings.LargerText, LargerText),
            new(Strings.SmallerText, SmallerText),
            new(Strings.NormalText, NormalText),
            new(Strings.ResetLayout, ResetLayout),
        ]);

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

    public IReadOnlyList<PanelMenuItem> PanelMenu { get; }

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

    [RelayCommand]
    private void DismissNotice() => Notice = null;
}

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Alerts;
using SMTx.Core.ClientLogs;

namespace SMTx.App.GameLog;

/// <param name="IsImportant">Decloaked or under attack.</param>
public sealed record GameLogItem(string Time, string Character, string Text, bool IsImportant);

/// <summary>What the EVE clients wrote in their game logs, the newest first.</summary>
public sealed partial class GameLogViewModel : PanelViewModel
{
    private const string Combat = "combat";

    private readonly LiveData _live;
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;

    public GameLogViewModel(string id, LiveData live, Navigation navigation, SettingsService settings)
        : base(id)
    {
        (_live, _navigation, _settings) = (live, navigation, settings);
        live.GameLinesChanged += Refresh;
        settings.Changed += OnSettingsChanged;
        OnDispose(() =>
        {
            live.GameLinesChanged -= Refresh;
            settings.Changed -= OnSettingsChanged;
        });
        Refresh();

        void OnSettingsChanged(AppSettings before)
        {
            if (before.Feed != settings.Current.Feed)
            {
                Refresh();
            }
        }
    }

    public static PanelInfo Info(LiveData live, Navigation navigation, SettingsService settings) => new(
        "game-log", () => Strings.PanelGameLog, Icons.GameLog, id => new GameLogViewModel(id, live, navigation, settings), Capabilities.ClientLogs);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial IReadOnlyList<GameLogItem> Items { get; private set; } = [];

    public bool IsEmpty => Items.Count == 0;

    private bool ShowCombat => (_settings.Current.Feed ?? new()).ShowCombat;

    [RelayCommand]
    private void OpenOptions() => _navigation.ShowOptions(GameLogOptionsViewModel.PanelId);

    [RelayCommand]
    private void Clear() => _live.ClearGameLines();

    private void Refresh() => Items =
    [
        .. _live.GameLines.Reverse().Where(line => ShowCombat || !line.Kind.Equals(Combat, StringComparison.OrdinalIgnoreCase))
            .Select(line => new GameLogItem(line.Time.ToLocalTime().ToString("T", Strings.Culture), line.Listener, line.Text, AlertEngine.TriggerOf(line) is not null)),
    ];
}

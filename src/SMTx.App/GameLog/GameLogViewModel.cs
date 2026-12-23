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
    private readonly SettingsService _settings;

    public GameLogViewModel(string id, LiveData live, SettingsService settings)
        : base(id)
    {
        (_live, _settings) = (live, settings);
        live.GameLinesChanged += Refresh;
        OnDispose(() => live.GameLinesChanged -= Refresh);
        Refresh();
    }

    public static PanelInfo Info(LiveData live, SettingsService settings) => new(
        "game-log", () => Strings.PanelGameLog, Icons.GameLog, id => new GameLogViewModel(id, live, settings), Capabilities.ClientLogs);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial IReadOnlyList<GameLogItem> Items { get; private set; } = [];

    public bool IsEmpty => Items.Count == 0;

    /// <summary>In a fight, every shot is a line.</summary>
    public bool ShowCombat
    {
        get => (_settings.Current.Feed ?? new()).ShowCombat;
        set
        {
            _settings.Change(s => s with { Feed = (s.Feed ?? new()) with { ShowCombat = value } });
            Refresh();
        }
    }

    [RelayCommand]
    private void Clear() => _live.ClearGameLines();

    private void Refresh() => Items =
    [
        .. _live.GameLines.Reverse().Where(line => ShowCombat || !line.Kind.Equals(Combat, StringComparison.OrdinalIgnoreCase))
            .Select(line => new GameLogItem(line.Time.ToLocalTime().ToString("T", Strings.Culture), line.Listener, line.Text, AlertEngine.TriggerOf(line) is not null)),
    ];
}

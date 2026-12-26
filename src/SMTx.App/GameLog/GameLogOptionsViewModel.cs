using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;

namespace SMTx.App.GameLog;

/// <summary>Which lines of the game logs are listed.</summary>
public sealed class GameLogOptionsViewModel : PanelViewModel
{
    public const string PanelId = "game-log";

    private readonly SettingsService _settings;

    public GameLogOptionsViewModel(string id, SettingsService settings)
        : base(id)
    {
        _settings = settings;
        settings.Changed += OnSettingsChanged;
        OnDispose(() => settings.Changed -= OnSettingsChanged);

        void OnSettingsChanged(AppSettings before)
        {
            if (before.Feed != settings.Current.Feed)
            {
                OnPropertyChanged(string.Empty);
            }
        }
    }

    public static PanelInfo Info(SettingsService settings) => new(
        PanelId, () => Strings.PanelGameLog, Icons.GameLog, id => new GameLogOptionsViewModel(id, settings), Capabilities.ClientLogs);

    /// <summary>In a fight, every shot is a line.</summary>
    public bool ShowCombat
    {
        get => (_settings.Current.Feed ?? new()).ShowCombat;
        set => _settings.Change(s => s with { Feed = (s.Feed ?? new()) with { ShowCombat = value } });
    }
}

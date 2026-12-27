using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;

namespace SMTx.App.GameLog;

/// <summary>Which lines of the game logs are listed, and which are put together.</summary>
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
            if (before.Feed != settings.Current.Feed || before.GameLog != settings.Current.GameLog)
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

    /// <summary>Not only the routine of the client.</summary>
    public bool GroupAll
    {
        get => Look.GroupAll;
        set => Change(Look with { GroupAll = value });
    }

    /// <summary>Nothing to choose about groups if there are none.</summary>
    public bool Group
    {
        get => Look.Group;
        set => Change(Look with { Group = value });
    }

    public decimal? GroupSeconds
    {
        get => Look.GroupSeconds;
        set
        {
            if (value is { } seconds)
            {
                Change(Look with { GroupSeconds = (int)Math.Clamp(seconds, GameLogSettings.FewestSeconds, GameLogSettings.MostSeconds) });
            }
        }
    }

    private GameLogSettings Look => _settings.Current.GameLog ?? new();

    private void Change(GameLogSettings look) => _settings.Change(s => s with { GameLog = look });
}

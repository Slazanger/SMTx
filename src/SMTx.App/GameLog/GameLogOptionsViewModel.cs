using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;

namespace SMTx.App.GameLog;

/// <summary>Which game log lines are listed, and which are grouped.</summary>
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

    /// <summary>In a fight, every shot is a separate line.</summary>
    public bool ShowCombat
    {
        get => _settings.Current.Feed.ShowCombat;
        set => _settings.Change(s => s with { Feed = s.Feed with { ShowCombat = value } });
    }

    /// <summary>Groups all messages, not only the client's routine ones.</summary>
    public bool GroupAll
    {
        get => Look.GroupAll;
        set => Change(Look with { GroupAll = value });
    }

    /// <summary>Without groups, there are no group options to choose.</summary>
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

    private GameLogSettings Look => _settings.Current.GameLog;

    private void Change(GameLogSettings look) => _settings.Change(s => s with { GameLog = look });
}

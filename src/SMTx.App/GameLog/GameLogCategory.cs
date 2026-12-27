using Avalonia;
using Avalonia.Controls;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.Core.Alerts;
using SMTx.Core.ClientLogs;

namespace SMTx.App.GameLog;

/// <summary>What an event in the game log is about.</summary>
public enum GameLogCategory
{
    /// <summary>Routine of the client: joining channels and quitting.</summary>
    System,
    Market,
    Combat,
    Navigation,
    Warning,

    /// <summary>Everything that is not known for certain to be one of the others.</summary>
    Other,
}

/// <summary>
/// Sorts events, and gives a control the look of their category: a class for the colour, which the theme knows, and the picture if it is an icon.
/// </summary>
public static class GameLogLook
{
    public static readonly AttachedProperty<GameLogCategory?> CategoryProperty = AvaloniaProperty.RegisterAttached<Control, GameLogCategory?>("Category", typeof(GameLogLook));

    // How EVE's own messages start, in English. In other languages only the kind that EVE writes in brackets tells something.
    private static readonly string[] Routine = ["Attempting to join a channel", "Are you sure you want to quit the game"];

    private static readonly string[] Market = ["The price you have chosen is"];

    private static readonly string[] Travel = ["Jumping from ", "Undocking from ", "Autopilot ", "Setting course to docking perimeter"];

    static GameLogLook() => CategoryProperty.Changed.AddClassHandler<Control, GameLogCategory?>((control, change) =>
    {
        if (change.OldValue.GetValueOrDefault() is { } before)
        {
            control.Classes.Remove(ClassOf(before));
        }

        if (change.NewValue.GetValueOrDefault() is { } category)
        {
            control.Classes.Add(ClassOf(category));
            if (control is PathIcon icon)
            {
                icon.Data = Converters.Shape(IconOf(category));
            }
        }
    });

    public static IReadOnlyList<GameLogCategory> All { get; } = Enum.GetValues<GameLogCategory>();

    public static GameLogCategory? GetCategory(Control control) => control.GetValue(CategoryProperty);

    public static void SetCategory(Control control, GameLogCategory? category) => control.SetValue(CategoryProperty, category);

    /// <summary>EVE's price warnings have the kind "warning", so the words are looked at first.</summary>
    public static GameLogCategory Of(GameLine line)
    {
        return IsKind("combat") ? GameLogCategory.Combat
            : AlertEngine.TriggerOf(line) is not null ? GameLogCategory.Warning
            : StartsWith(Routine) ? GameLogCategory.System
            : StartsWith(Market) ? GameLogCategory.Market
            : StartsWith(Travel) ? GameLogCategory.Navigation
            : IsKind("warning") ? GameLogCategory.Warning
            : GameLogCategory.Other;

        bool IsKind(string kind) => line.Kind.Equals(kind, StringComparison.OrdinalIgnoreCase);

        bool StartsWith(string[] starts) => Array.Exists(starts, start => line.Text.StartsWith(start, StringComparison.OrdinalIgnoreCase));
    }

    public static string NameOf(GameLogCategory category) => category switch
    {
        GameLogCategory.System => Strings.LogSystem,
        GameLogCategory.Market => Strings.LogMarket,
        GameLogCategory.Combat => Strings.LogCombat,
        GameLogCategory.Navigation => Strings.LogNavigation,
        GameLogCategory.Warning => Strings.LogWarning,
        _ => Strings.LogOther,
    };

    private static string IconOf(GameLogCategory category) => category switch
    {
        GameLogCategory.System => Icons.ClientClosed,
        GameLogCategory.Market => Icons.Market,
        GameLogCategory.Combat => Icons.Conflicts,
        GameLogCategory.Navigation => Icons.Route,
        GameLogCategory.Warning => Icons.Alerts,
        _ => Icons.Message,
    };

    private static string ClassOf(GameLogCategory category) => category switch
    {
        GameLogCategory.Market => "log-market",
        GameLogCategory.Combat => "log-combat",
        GameLogCategory.Navigation => "log-navigation",
        GameLogCategory.Warning => "log-warning",
        _ => "log-neutral",
    };
}

namespace SMTx.Core.Alerts;

/// <summary>What triggers an alert.</summary>
public enum AlertTrigger
{
    /// <summary>Hostiles were reported. Never for questions or "clear".</summary>
    Report,

    /// <summary>A mobile observatory decloaked a character.</summary>
    DecloakedByObservatory,

    /// <summary>A character was decloaked by being too close to a stargate.</summary>
    DecloakedByGate,

    /// <summary>A character was decloaked by anything else.</summary>
    Decloaked,

    /// <summary>A character is taking damage. Once per fight.</summary>
    UnderAttack,

    /// <summary>A ship was destroyed.</summary>
    Kill,
}

public enum AlertArea
{
    Anywhere,

    /// <summary>Within a number of gate jumps of a character.</summary>
    Jumps,

    /// <summary>In a character's danger zone, whose size is set for each character.</summary>
    DangerZone,

    /// <summary>In a bookmarked system that the player wants alerts about.</summary>
    Bookmarks,
}

[Flags]
public enum AlertActions
{
    None = 0,
    Sound = 1,
    Notification = 2,
    Flash = 4,
    Speech = 8,
}

/// <summary>When to alert the player, and how.</summary>
/// <param name="Id">Stays the same when the rule is changed.</param>
/// <param name="Texts">Only messages that contain one of these texts, or whose sender's name does. Empty for all.</param>
/// <param name="Characters">Only for these characters, by name. Empty for all.</param>
/// <param name="Jumps">For <see cref="AlertArea.Jumps"/>.</param>
/// <param name="AlsoUnknown">Also alert when the distance is unknown, because no system was recognised or nobody is online.</param>
/// <param name="Sound">The name of one of the app's sounds.</param>
/// <param name="QuietSeconds">
/// Do not repeat the alert for the same system or character until this much time has passed. For attacks it is counted from the last hit,
/// so it is also the time after which a new fight begins.
/// </param>
public sealed record AlertRule(
    string Id,
    AlertTrigger Trigger,
    bool IsOn = true,
    AlertActions Actions = AlertActions.Sound,
    IReadOnlyList<string>? Texts = null,
    AlertArea Area = AlertArea.Anywhere,
    int Jumps = 5,
    bool AlsoUnknown = true,
    IReadOnlyList<string>? Characters = null,
    string Sound = "woop",
    int QuietSeconds = 5)
{
    /// <summary>The rules of a new installation. Close to SMT's defaults, but SMT also flashes its window when a report names no known system.</summary>
    public static IReadOnlyList<AlertRule> Defaults { get; } =
    [
        new("report", AlertTrigger.Report),
        new("observatory", AlertTrigger.DecloakedByObservatory, Actions: AlertActions.Sound | AlertActions.Notification, Sound: "alarm"),
        new("gate", AlertTrigger.DecloakedByGate, Actions: AlertActions.Sound | AlertActions.Notification, Sound: "alarm"),
        new("decloak", AlertTrigger.Decloaked, Actions: AlertActions.Sound | AlertActions.Notification, Sound: "alarm"),
        new("attack", AlertTrigger.UnderAttack, IsOn: false, Actions: AlertActions.Sound | AlertActions.Notification, Sound: "alarm", QuietSeconds: 60),
        .. ForBookmarks,
    ];

    /// <summary>The rules that were added along with bookmarks. They do nothing until the player turns on alerts for a bookmark.</summary>
    public static IReadOnlyList<AlertRule> ForBookmarks =>
    [
        new("bookmark-report", AlertTrigger.Report, Actions: AlertActions.Sound | AlertActions.Notification, Area: AlertArea.Bookmarks, AlsoUnknown: false),
        new("bookmark-kill", AlertTrigger.Kill, Actions: AlertActions.Sound | AlertActions.Notification, Area: AlertArea.Bookmarks, AlsoUnknown: false, QuietSeconds: 60),
    ];
}

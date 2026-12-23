namespace SMTx.Core.Alerts;

/// <summary>What an alert is about.</summary>
public enum AlertTrigger
{
    /// <summary>Somebody reported hostiles. Never for questions and "clear".</summary>
    Report,

    /// <summary>A mobile observatory ended a character's cloak.</summary>
    DecloakedByObservatory,

    /// <summary>A stargate was too near for a cloak.</summary>
    DecloakedByGate,

    /// <summary>Anything else ended a character's cloak.</summary>
    Decloaked,

    /// <summary>A character takes damage. Once for each fight.</summary>
    UnderAttack,

    /// <summary>A ship was destroyed.</summary>
    Kill,
}

public enum AlertArea
{
    Anywhere,

    /// <summary>Within a number of gate jumps of a character.</summary>
    Jumps,

    /// <summary>In the danger zone of a character, which has its own size for each.</summary>
    DangerZone,

    /// <summary>In a system that the player marked, and wants to hear about.</summary>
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
/// <param name="Texts">Only messages with one of these texts in them or in the name of the sender. Empty for all.</param>
/// <param name="Characters">Only for these characters, by name. Empty for all.</param>
/// <param name="Jumps">For <see cref="AlertArea.Jumps"/>.</param>
/// <param name="AlsoUnknown">Alert as well when it is not known how far away it is, because no system was recognised or nobody is online.</param>
/// <param name="Sound">The name of one of the app's sounds.</param>
/// <param name="QuietSeconds">
/// Do not repeat the alert for the same system or character until this has passed. For attacks it counts from the last hit, which makes it the
/// time after which a new fight begins.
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
    /// <summary>What a new installation has. Close to SMT's defaults, but SMT also flashes its window when a report names no known system.</summary>
    public static IReadOnlyList<AlertRule> Defaults { get; } =
    [
        new("report", AlertTrigger.Report),
        new("observatory", AlertTrigger.DecloakedByObservatory, Actions: AlertActions.Sound | AlertActions.Notification, Sound: "alarm"),
        new("gate", AlertTrigger.DecloakedByGate, Actions: AlertActions.Sound | AlertActions.Notification, Sound: "alarm"),
        new("decloak", AlertTrigger.Decloaked, Actions: AlertActions.Sound | AlertActions.Notification, Sound: "alarm"),
        new("attack", AlertTrigger.UnderAttack, IsOn: false, Actions: AlertActions.Sound | AlertActions.Notification, Sound: "alarm", QuietSeconds: 60),
        .. ForBookmarks,
    ];

    /// <summary>Those that came with bookmarks. They say nothing until the player asks for alerts at one.</summary>
    public static IReadOnlyList<AlertRule> ForBookmarks =>
    [
        new("bookmark-report", AlertTrigger.Report, Actions: AlertActions.Sound | AlertActions.Notification, Area: AlertArea.Bookmarks, AlsoUnknown: false),
        new("bookmark-kill", AlertTrigger.Kill, Actions: AlertActions.Sound | AlertActions.Notification, Area: AlertArea.Bookmarks, AlsoUnknown: false, QuietSeconds: 60),
    ];
}

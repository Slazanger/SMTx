using Avalonia;
using Avalonia.Controls;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.Core.Intel;
using SMTx.Core.Kills;

namespace SMTx.App.Events;

/// <summary>How a list shows its events. Saved in the settings, so never rename one.</summary>
public enum EventMode
{
    /// <summary>One line per event, in columns.</summary>
    Compact,

    /// <summary>Everything that is known about each event.</summary>
    Feed,

    /// <summary>Grouped under the system they are about.</summary>
    Grouped,
}

/// <summary>The kind of event. Saved in the settings, so never rename one.</summary>
public enum EventKind
{
    ShipLost,
    PodLost,

    /// <summary>A report of hostiles.</summary>
    Hostile,

    /// <summary>A message that does not mention a known system or a number of hostiles.</summary>
    Activity,

    /// <summary>A report that a system is clear.</summary>
    Clear,
    Question,

    /// <summary>Kills at a gate that suggest somebody is waiting there. Only a guess, like the next one.</summary>
    Camp,

    /// <summary>Kills by the same pilots in several systems.</summary>
    Gang,
}

/// <summary>
/// Styles a control for a kind of event: a class for the colour, which the theme defines, and the picture if it is an icon.
/// </summary>
public static class EventLook
{
    public static readonly AttachedProperty<EventKind?> KindProperty = AvaloniaProperty.RegisterAttached<Control, EventKind?>("Kind", typeof(EventLook));

    static EventLook() => KindProperty.Changed.AddClassHandler<Control, EventKind?>((control, change) =>
    {
        if (change.OldValue.GetValueOrDefault() is { } before)
        {
            control.Classes.Remove(ClassOf(before));
        }

        if (change.NewValue.GetValueOrDefault() is { } kind)
        {
            control.Classes.Add(ClassOf(kind));
            if (control is PathIcon icon)
            {
                icon.Data = IconOf(kind) is { } path ? Converters.Shape(path) : null;
            }
        }
    });

    /// <summary>The kinds shown in the intel panel.</summary>
    public static IReadOnlyList<EventKind> InIntel { get; } = [EventKind.ShipLost, EventKind.PodLost, EventKind.Hostile, EventKind.Activity, EventKind.Clear, EventKind.Question];

    public static EventKind? GetKind(Control control) => control.GetValue(KindProperty);

    public static void SetKind(Control control, EventKind? kind) => control.SetValue(KindProperty, kind);

    public static EventKind Of(Kill kill) => kill.IsPod ? EventKind.PodLost : EventKind.ShipLost;

    public static EventKind Of(IntelReport report) =>
        report.IsQuestion ? EventKind.Question
        : report.IsClear ? EventKind.Clear
        : report.Hostiles is not null || !report.Places.IsEmpty ? EventKind.Hostile
        : EventKind.Activity;

    public static string NameOf(EventKind kind) => kind switch
    {
        EventKind.ShipLost => Strings.ShipKill,
        EventKind.PodLost => Strings.PodKill,
        EventKind.Hostile => Strings.IntelReport,
        EventKind.Activity => Strings.IntelNoSystem,
        EventKind.Clear => Strings.IntelClear,
        EventKind.Camp => Strings.PossibleCamp,
        EventKind.Gang => Strings.PossibleGang,
        _ => Strings.IntelQuestion,
    };

    /// <summary>Null for losses: they use pictures from the game's overview, which are in the theme. In a list, <see cref="OverviewIcons"/> shows what was lost
    /// instead.</summary>
    private static string? IconOf(EventKind kind) => kind switch
    {
        EventKind.ShipLost or EventKind.PodLost => null,
        EventKind.Hostile or EventKind.Camp => Icons.Alerts,
        EventKind.Gang => Icons.Fleet,
        EventKind.Activity => Icons.Activity,
        EventKind.Clear => Icons.Clear,
        _ => Icons.Message,
    };

    private static string ClassOf(EventKind kind) => kind switch
    {
        EventKind.ShipLost => "event-ship-lost",
        EventKind.PodLost => "event-pod-lost",
        EventKind.Hostile or EventKind.Camp or EventKind.Gang => "event-hostile",
        EventKind.Activity => "event-activity",
        EventKind.Clear => "event-clear",
        _ => "event-question",
    };
}

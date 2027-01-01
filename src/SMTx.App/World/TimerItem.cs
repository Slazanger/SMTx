using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using SMTx.App.Resources;
using SMTx.Core.Organisations;
using SMTx.Core.Sovereignty;

namespace SMTx.App.World;

/// <summary>How soon a timer runs out. Only affects its appearance.</summary>
public enum TimerUrgency
{
    /// <summary>In more than a day.</summary>
    Normal,

    /// <summary>Within a day.</summary>
    Upcoming,

    /// <summary>Within six hours.</summary>
    Soon,

    /// <summary>Within an hour.</summary>
    Imminent,

    /// <summary>The campaign is active.</summary>
    Active,
}

/// <param name="Value">Null for all.</param>
/// <param name="Mark">The active character's standing towards them. Null without a standing.</param>
public sealed record DefenderChoice(AllianceId? Value, string Name, NameMark? Mark = null)
{
    public override string ToString() => Name;
}

/// <summary>The facts about a sov campaign, with names in the player's language.</summary>
/// <param name="Region">Empty if the system is unknown.</param>
/// <param name="Mark">The active character's standing towards the defender. Null without a standing.</param>
public sealed record TimerFacts(Campaign Campaign, string System, string Structure, string Region, string Defender, NameMark? Mark = null);

/// <summary>One sov campaign in a list. The same item is kept as time passes, so that the list does not have to be rebuilt.</summary>
public sealed partial class TimerItem(TimerFacts facts, ICommand show, DateTimeOffset now) : ObservableObject
{
    private DateTimeOffset _now = now;

    public TimerFacts Facts { get; } = facts;

    /// <summary>Shows the system on the map.</summary>
    public ICommand Show { get; } = show;

    public string System => Facts.System;

    public string Place => Facts.Region.Length > 0 ? $"{Facts.Structure} · {Facts.Region}" : Facts.Structure;

    public string Defender => Strings.Format(Strings.Defender, Facts.Defender);

    public string Time => Strings.Format(Strings.EveTime, WorldText.Eve(Facts.Campaign.Start));

    /// <summary>The time until the campaign starts, or a note that it is active.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial string Countdown { get; private set; } = CountdownOf(facts.Campaign, now);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Score), nameof(HasProgress), nameof(Progress), nameof(Summary))]
    public partial TimerUrgency Urgency { get; private set; } = TimerLook.UrgencyOf(facts.Campaign, now);

    /// <summary>The state of an active campaign. Null before it starts, and while the server does not report it.</summary>
    public string? Score => HasProgress ? WorldText.State(Facts.Campaign, _now) : null;

    public bool HasProgress => Urgency == TimerUrgency.Active && Facts.Campaign.DefenderScore is not null;

    /// <summary>The defender's score, from 0 to 1.</summary>
    public double Progress => Facts.Campaign.DefenderScore ?? 0;

    /// <summary>Everything as text.</summary>
    public string Summary => $"{System} · {Place}\n{WorldText.State(Facts.Campaign, _now)}\n{Defender}{(Facts.Mark is { } mark ? $"\n{mark.Text}" : "")}";

    public void Update(DateTimeOffset now)
    {
        _now = now;
        Countdown = CountdownOf(Facts.Campaign, now);
        Urgency = TimerLook.UrgencyOf(Facts.Campaign, now);
    }

    private static string CountdownOf(Campaign campaign, DateTimeOffset now) => campaign.HasStarted(now) ? Strings.CampaignRunning : WorldText.Length(campaign.Start - now);
}

/// <summary>Gives a control the colour of a timer, by way of a style class that the theme defines.</summary>
public static class TimerLook
{
    public static readonly AttachedProperty<TimerUrgency?> UrgencyProperty = AvaloniaProperty.RegisterAttached<Control, TimerUrgency?>("Urgency", typeof(TimerLook));

    static TimerLook() => UrgencyProperty.Changed.AddClassHandler<Control, TimerUrgency?>((control, change) =>
    {
        if (change.OldValue.GetValueOrDefault() is { } before)
        {
            control.Classes.Remove(ClassOf(before));
        }

        if (change.NewValue.GetValueOrDefault() is { } urgency)
        {
            control.Classes.Add(ClassOf(urgency));
        }
    });

    public static TimerUrgency? GetUrgency(Control control) => control.GetValue(UrgencyProperty);

    public static void SetUrgency(Control control, TimerUrgency? urgency) => control.SetValue(UrgencyProperty, urgency);

    public static TimerUrgency UrgencyOf(Campaign campaign, DateTimeOffset now) => campaign.HasStarted(now) ? TimerUrgency.Active
        : (campaign.Start - now).TotalHours switch
        {
            < 1 => TimerUrgency.Imminent,
            < 6 => TimerUrgency.Soon,
            <= 24 => TimerUrgency.Upcoming,
            _ => TimerUrgency.Normal,
        };

    private static string ClassOf(TimerUrgency urgency) => urgency switch
    {
        TimerUrgency.Active => "timer-active",
        TimerUrgency.Imminent => "timer-imminent",
        TimerUrgency.Soon => "timer-soon",
        TimerUrgency.Upcoming => "timer-upcoming",
        _ => "timer-normal",
    };
}

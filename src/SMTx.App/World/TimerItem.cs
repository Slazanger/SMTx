using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using SMTx.App.Resources;
using SMTx.Core.Organisations;
using SMTx.Core.Sovereignty;

namespace SMTx.App.World;

/// <summary>How soon a timer runs out. Only for how it looks.</summary>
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

    /// <summary>The fight runs.</summary>
    Active,
}

/// <param name="Value">Null for all.</param>
/// <param name="Mark">What the active character thinks of them. Null without a standing.</param>
public sealed record DefenderChoice(AllianceId? Value, string Name, NameMark? Mark = null)
{
    public override string ToString() => Name;
}

/// <summary>What is known about a fight, with names in the player's language.</summary>
/// <param name="Region">Empty if the system is not known.</param>
/// <param name="Mark">What the active character thinks of the defender. Null without a standing.</param>
public sealed record TimerFacts(Campaign Campaign, string System, string Structure, string Region, string Defender, NameMark? Mark = null);

/// <summary>One fight over sovereignty in a list. It stays the same while the time goes on, so that the list does not have to be made again.</summary>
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

    /// <summary>How long it takes until the fight starts, or that it runs.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial string Countdown { get; private set; } = CountdownOf(facts.Campaign, now);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Score), nameof(HasProgress), nameof(Progress), nameof(Summary))]
    public partial TimerUrgency Urgency { get; private set; } = TimerLook.UrgencyOf(facts.Campaign, now);

    /// <summary>How a running fight stands. Null before it starts, and while the server does not say.</summary>
    public string? Score => HasProgress ? WorldText.State(Facts.Campaign, _now) : null;

    public bool HasProgress => Urgency == TimerUrgency.Active && Facts.Campaign.DefenderScore is not null;

    /// <summary>The score of the defender, from 0 to 1.</summary>
    public double Progress => Facts.Campaign.DefenderScore ?? 0;

    /// <summary>Everything in words.</summary>
    public string Summary => $"{System} · {Place}\n{WorldText.State(Facts.Campaign, _now)}\n{Defender}{(Facts.Mark is { } mark ? $"\n{mark.Text}" : "")}";

    public void Update(DateTimeOffset now)
    {
        _now = now;
        Countdown = CountdownOf(Facts.Campaign, now);
        Urgency = TimerLook.UrgencyOf(Facts.Campaign, now);
    }

    private static string CountdownOf(Campaign campaign, DateTimeOffset now) => campaign.HasStarted(now) ? Strings.CampaignRunning : WorldText.Length(campaign.Start - now);
}

/// <summary>Gives a control the colour of a timer: a class, which the theme knows.</summary>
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

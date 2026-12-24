using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Core.Organisations;
using SMTx.Core.Scans;
using SMTx.Map;

namespace SMTx.App.Scans;

/// <summary>How much a pilot kills in one hour of the day.</summary>
/// <param name="Height">Of its bar.</param>
/// <param name="Text">The same in words.</param>
public sealed record HourBar(double Height, bool IsNow, string Text);

/// <summary>A note that the player can put on a pilot.</summary>
public sealed class PilotNote(string name, bool isOn, Action<bool> set)
{
    public string Name { get; } = name;

    public bool IsOn
    {
        get => isOn;
        set => set(value);
    }
}

/// <summary>A pilot in the list, with more about them while it is open.</summary>
public sealed record PilotItem(string Name, string Group, string Text, SKColor Colour, IRelayCommand Toggle, PilotDetails? Details)
{
    public bool IsOpen => Details is not null;
}

/// <summary>What is known about one pilot.</summary>
/// <param name="Hours">Empty if it is not known.</param>
public sealed record PilotDetails(byte[]? Portrait, string Text, IReadOnlyList<HourBar> Hours, IReadOnlyList<PilotNote> Notes, IRelayCommand OpenZKillboard, IRelayCommand OpenEveWho, IRelayCommand OpenDotlan)
{
    public bool HasHours => Hours.Count > 0;
}

/// <summary>Puts what is known about pilots into words.</summary>
internal sealed class PilotText(ScanService scans, WorldData world, MapWorkspace maps, ISystemServices services)
{
    private const int MostShips = 3;
    private const double LowestBar = 2, HighestBar = 36;
    private static readonly SKColor Plain = new(0xFF8A95A3), High = new(0xFFFF4B4B), Medium = new(0xFFFFCA28);

    private static readonly (PilotTags Tag, Func<string> Name)[] Tags =
    [
        (PilotTags.FleetCommander, () => Strings.PilotCommander),
        (PilotTags.CloakyCamper, () => Strings.PilotCamper),
        (PilotTags.JumpFreighterHunter, () => Strings.PilotHunter),
        (PilotTags.Ganker, () => Strings.PilotGanker),
    ];

    public static SKColor ColourOf(StandingLevel level) => level == StandingLevel.Neutral ? Plain : LensColours.OfStanding(level - StandingLevel.Neutral);

    public string NameOf(long group) => world.NameOf(group) ?? Strings.UnknownName;

    public PilotItem Make(Pilot pilot, bool isOpen, Action toggle)
    {
        var record = scans.RecordOf(pilot.Id);
        var tags = scans.Pilots.TagsOf(pilot.Id);
        var level = scans.StandingOf(pilot);
        var colour = level != StandingLevel.Neutral ? ColourOf(level) : record?.Level switch { ThreatLevel.High => High, ThreatLevel.Medium => Medium, _ => Plain };
        string group = string.Join(" · ", new[] { NameOf(pilot.Affiliation.Corporation.Value), pilot.Affiliation.Alliance is { } alliance ? NameOf(alliance.Value) : null, level == StandingLevel.Neutral ? null : WorldText.Of(level) }.OfType<string>());
        string text = string.Join(" · ", new[]
        {
            record is null ? null : ThreatOf(record),
            record?.FliesMonitor == true && !tags.HasFlag(PilotTags.FleetCommander) ? Strings.PilotMayCommand : null,
            record?.MayLightCyno == true ? Strings.PilotMayCyno : null,
        }.OfType<string>().Concat(Tags.Where(tag => tags.HasFlag(tag.Tag)).Select(tag => tag.Name())));
        return new(pilot.Name, group, text, colour, new RelayCommand(toggle), isOpen ? Open(pilot, record, tags) : null);
    }

    private PilotDetails Open(Pilot pilot, PilotRecord? record, PilotTags tags)
    {
        var (corporation, alliance) = (pilot.Affiliation.Corporation, pilot.Affiliation.Alliance);
        return new(
            world.PortraitOf(pilot.Id), record is null ? Strings.PilotNotAsked : TextOf(record), HoursOf(record),
            [.. Tags.Select(tag => new PilotNote(tag.Name(), tags.HasFlag(tag.Tag), isOn => scans.Tag(pilot.Id, tag.Tag, isOn)))],
            To($"https://zkillboard.com/character/{pilot.Id}/"), To($"https://evewho.com/character/{pilot.Id}"),
            To(alliance is { } id ? $"https://evemaps.dotlan.net/alliance/{id}" : $"https://evemaps.dotlan.net/corp/{corporation}"));

        IRelayCommand To(string page) => new AsyncRelayCommand(() => services.OpenAsync(new Uri(page)));
    }

    private static string ThreatOf(PilotRecord record) => record.Fights == 0 ? Strings.PilotNoFights : Strings.Format(record.Level switch
    {
        ThreatLevel.High => Strings.ThreatHigh,
        ThreatLevel.Medium => Strings.ThreatMedium,
        _ => Strings.ThreatLow,
    }, record.Threat);

    private string TextOf(PilotRecord record)
    {
        if (record.Fights == 0)
        {
            return Strings.PilotNoFights;
        }

        string ships = string.Join(", ", record.Ships.Select(ship => world.Ships.Find(ship.Ship)?.Name.In(maps.Language)).OfType<string>().Take(MostShips));
        return string.Join('\n', new[]
        {
            Strings.Format(Strings.PilotFights, record.Kills.ToString("N0", Strings.Culture), record.Losses.ToString("N0", Strings.Culture), record.SoloKills.ToString("N0", Strings.Culture)),
            record.Style switch
            {
                FightStyle.Fleet => Strings.StyleFleet,
                FightStyle.Alone => Strings.StyleAlone,
                FightStyle.Mixed => Strings.StyleMixed,
                _ => Strings.StyleUnknown,
            },
            ships.Length > 0 ? Strings.Format(Strings.PilotShips, ships) : null,
            record.FliesMonitor ? Strings.PilotMonitor : null,
            record.MayLightCyno ? Strings.Format(Strings.PilotCyno, record.CynoLosses, record.Losses) : null,
            record.BusiestHour is { } hour ? Strings.Format(record.IsBusyAt(world.Now) ? Strings.PilotBusyNow : Strings.PilotBusy, $"{hour:00}:00") : null,
        }.OfType<string>());
    }

    private HourBar[] HoursOf(PilotRecord? record)
    {
        if (record?.BusiestHour is not { } best)
        {
            return [];
        }

        int now = world.Now.UtcDateTime.Hour;
        return [.. record.Hours.Select((kills, hour) => new HourBar(LowestBar + (HighestBar * kills / record.Hours[best]), hour == now, Strings.Format(Strings.PilotHour, $"{hour:00}:00", kills)))];
    }
}

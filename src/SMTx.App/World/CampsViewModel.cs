using CommunityToolkit.Mvvm.ComponentModel;
using SMTx.App.Events;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Kills;

namespace SMTx.App.World;

/// <summary>Possible gatecamps and gangs, based on kills. They are guesses, so they are kept apart from the kills themselves, which are facts.</summary>
public sealed partial class CampsViewModel : KillPanelViewModel
{
    public const string PanelId = "camps";

    private readonly LiveSituation _situation;

    public CampsViewModel(string id, LiveData live, WorldData world, LiveSituation situation, MapWorkspace maps, Navigation navigation, SettingsService settings, SystemActions actions)
        : base(id, live, world, situation, maps, navigation, settings)
    {
        _situation = situation;
        List = new EventRows(live, maps, navigation, actions, settings.Current.Feed.CampMode, mode => settings.Change(s => s with { Feed = s.Feed with { CampMode = mode } }));
        situation.StandingsChanged += Refresh;
        OnDispose(() => situation.StandingsChanged -= Refresh);
    }

    public static PanelInfo Info(AppServices app, SystemActions actions) => new(
        PanelId, () => Strings.PanelCamps, Icons.Camps, id => new CampsViewModel(id, app.Live, app.World, app.Situation, app.Maps, app.Navigation, app.Settings, actions));

    /// <summary>Gatecamps first, then gangs.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasItems), nameof(TabName))]
    public partial IReadOnlyList<EventItem> Items { get; private set; } = [];

    public override string? TabName => Counted(Strings.PanelCamps, Items.Count);

    public bool HasItems => Items.Count > 0;

    public EventRows List { get; }

    protected override IDisposable? Lease() => World.Use(WorldParts.Standings);

    protected override void Fill(KillPicture picture)
    {
        var used = new HashSet<long>();
        Items = [.. picture.Camps.Where(camp => IsInScope(camp.System)).Select(Make), .. picture.Gangs.Where(gang => IsInScope(gang.System)).Select(gang => Make(gang, used))];
        List.Show(Items);
        Empty = HasItems ? null
            : !picture.Camps.IsEmpty || !picture.Gangs.IsEmpty ? Strings.CampsAllHidden
            : WhyNoKills(picture) ?? Strings.CampsNone;
    }

    private EventItem Make(GateCamp camp)
    {
        long id = ((long)camp.System.Value << 32) | (uint)camp.Gate.Value;
        var near = Near(camp.System);
        return Made.Get(id, (camp, near), () =>
        {
            string says = Strings.Format(Strings.CampSays, camp.Victims, camp.Pilots) + (WorldText.Dangers(camp) is { Length: > 0 } dangers ? $" · {dangers}" : "");
            return Item(id, camp.Last, camp.System, near, EventKind.Camp, "", "", [[Plain(Strings.Format(Strings.CampAt, Maps.Name(camp.System), Maps.Name(camp.Gate)))], [Plain(says)]],
                [[Plain($"→ {Maps.Name(camp.Gate)}")], [Plain(says)]]);
        });
    }

    private EventItem Make(Gang gang, HashSet<long> used)
    {
        // The first system identifies a gang best, because the others change as it moves.
        long id = -(gang.Path[0].Time.ToUnixTimeSeconds() << 27 | (uint)(gang.Path[0].System.Value & 0x7FFFFFF));
        while (!used.Add(id))
        {
            id--;
        }

        var near = Near(gang.System);
        string says = Strings.Format(Strings.GangSays, gang.Pilots, gang.Kills, WorldText.Of(gang.Leader, Maps, World)), path = string.Join(" → ", gang.Path.Select(stop => Maps.Name(stop.System)));
        var mark = NameMark.Of(_situation, gang.Leader?.Alliance, World.NameOf(gang.Leader?.Alliance));
        return Made.Get(id, (gang.Last, near, says, path, mark), () =>
            Item(id, gang.Last, gang.System, near, EventKind.Gang, "", "", [[Plain(Strings.Format(Strings.GangIn, Maps.Name(gang.System)))], NameWords.Of(says, mark), [Plain(path)]], [[Plain(path)], NameWords.Of(says, mark)]));
    }
}

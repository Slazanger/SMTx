using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Events;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.World;
using SMTx.Core.Intel;
using SMTx.Core.Kills;
using SMTx.Core.Maps;

namespace SMTx.App.Intel;

/// <param name="Jumps">Only show reports within this many jumps. Null for all.</param>
/// <param name="Short">A shorter name for narrow panels.</param>
public sealed record DistanceChoice(int? Jumps, string Name, string Short);

/// <param name="Kind">Only show events of this kind. Null for all.</param>
public sealed record KindChoice(EventKind? Kind, string Name);

/// <param name="Minutes">How far back to show events, in minutes. Null for all.</param>
public sealed record TimeChoice(int? Minutes, string Name);

/// <summary>Reports from the intel channels and kills nearby, sorted by newest or nearest first.</summary>
public sealed partial class IntelViewModel : PanelViewModel
{
    public const string PanelId = "intel";

    /// <summary>When no distance is chosen, only kills within this many jumps are of interest.</summary>
    private const int KillJumps = 5;

    private const int MaxEntries = 250;

    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly LiveSituation _situation;
    private readonly MapWorkspace _maps;
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;
    private readonly ISystemServices _services;
    private readonly EventCache _made = new();

    public IntelViewModel(
        string id, LiveData live, WorldData world, LiveSituation situation, MapWorkspace maps, Navigation navigation, SettingsService settings, ISystemServices services, SystemActions actions)
        : base(id)
    {
        (_live, _world, _situation, _maps, _navigation, _settings, _services) = (live, world, situation, maps, navigation, settings, services);
        List = new EventRows(live, maps, navigation, actions, Feed.Mode, mode => settings.Change(s => s with { Feed = Feed with { Mode = mode } }));
        Distances =
        [
            new(null, Strings.AnyDistance, "∞"),
            .. new[] { 0, 2, 5, 10, 20 }.Select(jumps => new DistanceChoice(jumps, Strings.Format(Strings.WithinJumps, jumps), $"≤ {Strings.Format(Strings.JumpsShort, jumps)}")),
        ];
        Kinds = [new(null, Strings.AnyKind), .. EventLook.InIntel.Select(kind => new KindChoice(kind, EventLook.NameOf(kind)))];
        Times = [new(null, Strings.AnyTime), .. new[] { 5, 15, 30 }.Select(minutes => new TimeChoice(minutes, Strings.Format(Strings.LastMinutes, minutes)))];
        live.IntelChanged += Refresh;
        live.CharactersChanged += Refresh;
        live.StatusChanged += Refresh;
        live.Ticked += OnTicked;
        situation.KillsChanged += Refresh;
        situation.StandingsChanged += Refresh;
        world.Changed += OnWorldChanged;
        OnDispose(() =>
        {
            live.IntelChanged -= Refresh;
            live.CharactersChanged -= Refresh;
            live.StatusChanged -= Refresh;
            live.Ticked -= OnTicked;
            situation.KillsChanged -= Refresh;
            situation.StandingsChanged -= Refresh;
            world.Changed -= OnWorldChanged;
        });
        Refresh();

        void OnWorldChanged(WorldParts parts)
        {
            if (parts.HasFlag(WorldParts.Names) && ShowKills)
            {
                Refresh();
            }
        }

        // Events only drop out of the list by themselves when a time range is set.
        void OnTicked()
        {
            if (Feed.Minutes is not null && Items.Any(item => !IsInTime(item.When, item.IsKill)))
            {
                Refresh();
            }
        }
    }

    public static PanelInfo Info(AppServices app, SystemActions actions) => new(
        PanelId, () => Strings.PanelIntel, Icons.Intel, id => new IntelViewModel(id, app.Live, app.World, app.Situation, app.Maps, app.Navigation, app.Settings, app.System, actions), Capabilities.ClientLogs);

    /// <summary>The events as rows.</summary>
    public EventRows List { get; }

    /// <summary>The events that pass the filters, in order, regardless of how they are displayed.</summary>
    public IReadOnlyList<EventItem> Items { get; private set; } = [];

    public override string? TabName => Counted(Strings.PanelIntel, Items.Count, MaxEntries);

    /// <summary>Why the list is empty. Null if it is not.</summary>
    [ObservableProperty]
    public partial string? Empty { get; private set; }

    public IReadOnlyList<DistanceChoice> Distances { get; }

    public IReadOnlyList<KindChoice> Kinds { get; }

    public IReadOnlyList<TimeChoice> Times { get; }

    public DistanceChoice Distance
    {
        get => Distances.FirstOrDefault(choice => choice.Jumps == Feed.Jumps) ?? Distances[0];
        set
        {
            if (value is not null)
            {
                Change(Feed with { Jumps = value.Jumps });
            }
        }
    }

    public KindChoice Kind
    {
        get => Kinds.FirstOrDefault(choice => choice.Kind == Feed.Kind) ?? Kinds[0];
        set
        {
            if (value is not null)
            {
                Change(Feed with { Kind = value.Kind });
            }
        }
    }

    public TimeChoice Time
    {
        get => Times.FirstOrDefault(choice => choice.Minutes == Feed.Minutes) ?? Times[0];
        set
        {
            if (value is not null)
            {
                Change(Feed with { Minutes = value.Minutes });
            }
        }
    }

    public bool NearestFirst
    {
        get => Feed.NearestFirst;
        set => Change(Feed with { NearestFirst = value });
    }

    public bool HideQuiet
    {
        get => Feed.HideQuiet;
        set => Change(Feed with { HideQuiet = value });
    }

    /// <summary>Whether to show kills near a character among the reports.</summary>
    public bool ShowKills
    {
        get => Feed.Kills;
        set => Change(Feed with { Kills = value });
    }

    /// <summary>Whether any of the filters behind the button hides something.</summary>
    public bool HasFilters => Feed is not { HideQuiet: false, Kills: true, Kind: null, Minutes: null };

    private FeedSettings Feed => _settings.Current.Feed;

    /// <summary>A report's state in a word or two.</summary>
    public static string StateOf(IntelReport report) =>
        report.IsQuestion ? Strings.IntelQuestion
        : report.IsClear ? Strings.IntelClear
        : report.Hostiles is { } hostiles ? Strings.Format(Strings.IntelHostiles, hostiles)
        : report.Places.IsEmpty ? Strings.IntelNoSystem
        : Strings.IntelReport;

    public static ImmutableArray<IntelWord> WordsOf(IntelMessage message) => [.. message.Parts.Select(part => new IntelWord(message.TextOf(part), part.Kind, part.IsGuess))];

    protected override IDisposable? Lease() => ShowKills ? _world.Use(WorldParts.Standings) : null;

    [RelayCommand]
    private void Clear() => _live.ClearIntel();

    private void Change(FeedSettings feed)
    {
        if (feed == Feed)
        {
            return;
        }

        bool anew = feed.NearestFirst != Feed.NearestFirst;
        _settings.Change(s => s with { Feed = feed });
        OnPropertyChanged(nameof(Distance));
        OnPropertyChanged(nameof(Kind));
        OnPropertyChanged(nameof(Time));
        OnPropertyChanged(nameof(NearestFirst));
        OnPropertyChanged(nameof(HideQuiet));
        OnPropertyChanged(nameof(ShowKills));
        OnPropertyChanged(nameof(HasFilters));
        RenewLease();
        Refresh(anew);
    }

    private void Refresh() => Refresh(anew: false);

    private void Refresh(bool anew)
    {
        var all = _live.Intel.Reports;
        var shown = all.Select(report => new Entry(report, report.Time, EventLook.Of(report), NearestTo(report)))
            .Where(entry => Feed.Jumps is not { } most || entry.Near is null || entry.Near.Value.Jumps <= most)
            .Where(entry => !Feed.HideQuiet || entry.Kind is not (EventKind.Question or EventKind.Clear))
            .Concat(NearKills())
            .Where(entry => (Feed.Kind is not { } kind || entry.Kind == kind) && IsInTime(entry.Time, entry.Source is Kill))
            .OrderByDescending(entry => entry.Time);

        // Events at the same distance stay sorted by newest first. Events without a known location come last.
        _made.Start();
        Items = [.. (Feed.NearestFirst ? shown.OrderBy(entry => entry.Near?.Jumps ?? int.MaxValue) : shown).Take(MaxEntries).Select(entry => ItemOf(entry))];
        Empty = Items.Count > 0 ? null
            : !all.IsEmpty ? Strings.IntelAllHidden
            : _live.Status.State == Core.Sources.SourceState.Live ? Strings.IntelNothingYet
            : SourcesViewModel.TextOf(_live.Status);
        List.Show(Items, Feed.NearestFirst, anew);
        OnPropertyChanged(nameof(TabName));
    }

    /// <summary>Kills are filtered relative to the moment the player is looking back to. Reports are always relative to now.</summary>
    private bool IsInTime(DateTimeOffset time, bool isKill) => Feed.Minutes is not { } minutes || (isKill ? _situation.Moment : _live.Now) - time <= TimeSpan.FromMinutes(minutes);

    private IEnumerable<Entry> NearKills()
    {
        foreach (var kill in Feed.Kills ? _situation.Kills.Kills : [])
        {
            if (_live.NearestTo(kill.System) is { } near && near.Jumps <= (Feed.Jumps ?? KillJumps))
            {
                var mark = NameMark.Of(_situation, kill.Victim.Alliance, _world.NameOf(kill.Victim.Alliance));
                yield return new(kill, kill.Time, EventLook.Of(kill), (near.Character.Name, near.Jumps), WorldText.Of(kill.Victim, _maps, _world) + (mark is null ? "" : $" · {mark.Text}"), mark);
            }
        }
    }

    private EventItem ItemOf(Entry entry) => entry.Source is Kill kill
        ? _made.Get(-kill.Id, entry, () => Make(kill, entry))
        : _made.Get(((IntelReport)entry.Source).Id, entry, () => Make((IntelReport)entry.Source, entry));

    private EventItem Make(Kill kill, Entry entry)
    {
        var ship = new IntelWord(WorldText.Ship(kill, _maps, _world), IntelPartKind.Ship, false);
        string worth = WorldText.Isk(kill.Value);
        return new(
            -kill.Id, kill.Time, TimeText(kill.Time), Strings.SourceKills, entry.Who!, NameOf(kill.System), kill.System,
            DistanceText(entry.Near), JumpsText(entry.Near), entry.Kind, EventLook.NameOf(entry.Kind), IsOld: false,
            [[ship, new IntelWord($" · {worth}", IntelPartKind.Text, false)]], [[ship]], worth,
            new RelayCommand(() => Show(kill.System)), new AsyncRelayCommand(() => _services.OpenAsync(KillsViewModel.PageOf(kill))))
        {
            SenderMark = entry.Mark,
            Overview = WorldText.OverviewOf(kill, _world),
        };
    }

    private (string Name, int Jumps)? NearestTo(IntelReport report)
    {
        (string Name, int Jumps)? best = null;
        foreach (var place in report.Places)
        {
            if (_live.NearestTo(place.System!.Value) is { } near && !(best?.Jumps <= near.Jumps))
            {
                best = (near.Character.Name, near.Jumps);
            }
        }

        return best;
    }

    private EventItem Make(IntelReport report, Entry entry)
    {
        var links = report.Messages.SelectMany(message => message.Parts.Where(part => part.Kind == IntelPartKind.Link).Select(message.TextOf))
            .Select(text => Uri.TryCreate(text.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? $"https://{text}" : text, UriKind.Absolute, out var page) && page.Scheme is "https" or "http" ? page : null).OfType<Uri>().Distinct().ToList();
        var systems = report.Places.Select(place => place.System!.Value).ToList();
        ImmutableArray<ImmutableArray<IntelWord>> lines = [.. report.Messages.Select(WordsOf)];
        ImmutableArray<ImmutableArray<IntelWord>> brief = report.Places.Length == 1 ? [.. lines.Select(WithoutPlace)] : lines;
        return new EventItem(
            report.Id, report.Time, TimeText(report.Time), report.Channel, report.Sender,
            systems.Count == 0 ? null : string.Join(", ", report.Places.Select(place => NameOf(place.System!.Value) + (place.IsGuess ? "?" : ""))),
            systems.Count == 0 ? null : systems[0],
            DistanceText(entry.Near), JumpsText(entry.Near), entry.Kind, StateOf(report), report.IsOld, lines, brief, Worth: null,
            new RelayCommand(() => Show(systems[0]), () => systems.Count > 0),
            links.Count == 0 ? null : new AsyncRelayCommand(() => OpenAsync(links)));
    }

    /// <summary>A message without the system it starts with, for rows that already name the system. The whole message if nothing else would be left.</summary>
    private static ImmutableArray<IntelWord> WithoutPlace(ImmutableArray<IntelWord> line)
    {
        int start = 0;
        while (start < line.Length && (line[start].Kind == IntelPartKind.System || string.IsNullOrWhiteSpace(line[start].Text)))
        {
            start++;
        }

        return start == line.Length ? line : [line[start] with { Text = line[start].Text.TrimStart() }, .. line[(start + 1)..]];
    }

    private static string TimeText(DateTimeOffset time) => time.ToLocalTime().ToString("t", Strings.Culture);

    private static string DistanceText(string character, int jumps) => Strings.Format(Strings.JumpsFrom, jumps, character);

    private static string? DistanceText((string Name, int Jumps)? near) => near is { } nearest ? DistanceText(nearest.Name, nearest.Jumps) : null;

    private static string? JumpsText((string Name, int Jumps)? near) => near is { } nearest ? Strings.Format(Strings.JumpsShort, nearest.Jumps) : null;

    private async Task OpenAsync(IReadOnlyList<Uri> links)
    {
        foreach (var link in links)
        {
            await _services.OpenAsync(link);
        }
    }

    private void Show(SystemId system) => _navigation.ShowSystem(system);

    private string NameOf(SystemId system) => _maps.Data[system].Name.In(_maps.Language);

    /// <summary>The data that an event is made from.</summary>
    /// <param name="Source">A report or a kill.</param>
    /// <param name="Mark">The standing towards the victim's alliance.</param>
    /// <param name="Who">Who lost the ship. Their name may only become known later.</param>
    private readonly record struct Entry(object Source, DateTimeOffset Time, EventKind Kind, (string Name, int Jumps)? Near, string? Who = null, NameMark? Mark = null);
}

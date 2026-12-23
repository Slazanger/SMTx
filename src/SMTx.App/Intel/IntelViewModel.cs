using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.World;
using SMTx.Core.Characters;
using SMTx.Core.Intel;
using SMTx.Core.Kills;
using SMTx.Core.Maps;

namespace SMTx.App.Intel;

/// <summary>Part of a message, to be shown in its own way.</summary>
public sealed record IntelWord(string Text, IntelPartKind Kind, bool IsGuess);

/// <param name="Jumps">Only reports within this many jumps. Null for all.</param>
public sealed record DistanceChoice(int? Jumps, string Name);

/// <summary>One report in the feed.</summary>
/// <param name="Place">The systems it is about, in the player's language.</param>
/// <param name="Distance">How far that is from the nearest character.</param>
/// <param name="State">What kind of report it is, in words, because colour alone is not enough.</param>
/// <param name="Lines">The messages, taken apart.</param>
public sealed record IntelItem(
    long Id, string Time, string Channel, string Sender, string? Place, string? Distance, string State, bool IsHostile, bool IsClear, bool IsOld,
    ImmutableArray<ImmutableArray<IntelWord>> Lines, IRelayCommand Show, IAsyncRelayCommand? OpenLink)
{
    public bool HasLink => OpenLink is not null;

    public bool IsKill { get; init; }
}

/// <summary>What the intel channels said, with the newest or the nearest first.</summary>
public sealed partial class IntelViewModel : PanelViewModel
{
    /// <summary>With no distance chosen, kills are only of interest this near.</summary>
    private const int KillJumps = 5;

    private const int Most = 250;

    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly Situation _situation;
    private readonly MapWorkspace _maps;
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;
    private readonly ISystemServices _services;

    public IntelViewModel(string id, LiveData live, WorldData world, Situation situation, MapWorkspace maps, Navigation navigation, SettingsService settings, ISystemServices services)
        : base(id)
    {
        (_live, _world, _situation, _maps, _navigation, _settings, _services) = (live, world, situation, maps, navigation, settings, services);
        Distances = [new(null, Strings.AnyDistance), .. new[] { 0, 2, 5, 10, 20 }.Select(jumps => new DistanceChoice(jumps, Strings.Format(Strings.WithinJumps, jumps)))];
        live.IntelChanged += Refresh;
        live.CharactersChanged += Refresh;
        live.StatusChanged += Refresh;
        situation.KillsChanged += Refresh;
        world.Changed += OnWorldChanged;
        OnDispose(() =>
        {
            live.IntelChanged -= Refresh;
            live.CharactersChanged -= Refresh;
            live.StatusChanged -= Refresh;
            situation.KillsChanged -= Refresh;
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
    }

    public static PanelInfo Info(LiveData live, WorldData world, Situation situation, MapWorkspace maps, Navigation navigation, SettingsService settings, ISystemServices services) => new(
        "intel", () => Strings.PanelIntel, Icons.Intel, id => new IntelViewModel(id, live, world, situation, maps, navigation, settings, services), Capabilities.ClientLogs);

    [ObservableProperty]
    public partial IReadOnlyList<IntelItem> Items { get; private set; } = [];

    /// <summary>Why there is nothing to see. Null if there is something.</summary>
    [ObservableProperty]
    public partial string? Empty { get; private set; }

    public IReadOnlyList<DistanceChoice> Distances { get; }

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

    /// <summary>Kills near a character, between the reports.</summary>
    public bool ShowKills
    {
        get => Feed.Kills;
        set => Change(Feed with { Kills = value });
    }

    private FeedSettings Feed => _settings.Current.Feed ?? new();

    /// <summary>What to say about a report in a word or two.</summary>
    public static string StateOf(IntelReport report) =>
        report.IsQuestion ? Strings.IntelQuestion
        : report.IsClear ? Strings.IntelClear
        : report.Hostiles is { } hostiles ? Strings.Format(Strings.IntelHostiles, hostiles)
        : report.Places.IsEmpty ? Strings.IntelNoSystem
        : Strings.IntelReport;

    public static ImmutableArray<IntelWord> WordsOf(IntelMessage message) => [.. message.Parts.Select(part => new IntelWord(message.TextOf(part), part.Kind, part.IsGuess))];

    [RelayCommand]
    private void Clear() => _live.ClearIntel();

    private void Change(FeedSettings feed)
    {
        _settings.Change(s => s with { Feed = feed });
        Refresh();
    }

    private void Refresh()
    {
        var all = _live.Intel.Reports;
        var shown = all.Select(report => (Report: report, Near: NearestTo(report)))
            .Where(item => Feed.Jumps is not { } most || item.Near is null || item.Near.Value.Jumps <= most)
            .Where(item => !Feed.HideQuiet || !(item.Report.IsQuestion || item.Report.IsClear))
            .Select(item => (item.Report.Time, item.Near, Make: (Func<IntelItem>)(() => Make(item)))).Concat(NearKills()).OrderByDescending(item => item.Time);

        // Within the same distance the newest stays first. What nobody can place comes last.
        Items = [.. (Feed.NearestFirst ? shown.OrderBy(item => item.Near?.Jumps ?? int.MaxValue) : (IEnumerable<(DateTimeOffset Time, (string Name, int Jumps)? Near, Func<IntelItem> Make)>)shown).Take(Most).Select(item => item.Make())];
        Empty = Items.Count > 0 ? null
            : !all.IsEmpty ? Strings.IntelAllHidden
            : _live.Status.State == Core.Sources.SourceState.Live ? Strings.IntelNothingYet
            : SourcesViewModel.TextOf(_live.Status);
    }

    private IEnumerable<(DateTimeOffset Time, (string Name, int Jumps)? Near, Func<IntelItem> Make)> NearKills()
    {
        foreach (var kill in Feed.Kills ? _situation.Kills.Kills : [])
        {
            if (_live.NearestTo(kill.System) is { } near && near.Jumps <= (Feed.Jumps ?? KillJumps))
            {
                yield return (kill.Time, (near.Character.Name, near.Jumps), () => Make(kill, near));
            }
        }
    }

    private IntelItem Make(Kill kill, (Character Character, int Jumps) near) => new(
        -kill.Id, kill.Time.ToLocalTime().ToString("t", Strings.Culture), Strings.SourceKills, WorldText.Of(kill.Victim, _maps, _world), NameOf(kill.System),
        Strings.Format(Strings.JumpsFrom, near.Jumps, near.Character.Name), kill.IsPod ? Strings.PodKill : Strings.ShipKill, IsHostile: false, IsClear: false, IsOld: false,
        [[new IntelWord(WorldText.Ship(kill, _maps, _world), IntelPartKind.Ship, false), new IntelWord($" · {WorldText.Isk(kill.Value)}", IntelPartKind.Text, false)]],
        new RelayCommand(() => Show(kill.System)), new AsyncRelayCommand(() => _services.OpenAsync(KillsViewModel.PageOf(kill))))
    { IsKill = true };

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

    private IntelItem Make((IntelReport Report, (string Name, int Jumps)? Near) item)
    {
        var (report, near) = item;
        var links = report.Messages.SelectMany(message => message.Parts.Where(part => part.Kind == IntelPartKind.Link).Select(message.TextOf))
            .Select(text => Uri.TryCreate(text.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? $"https://{text}" : text, UriKind.Absolute, out var page) && page.Scheme is "https" or "http" ? page : null).OfType<Uri>().Distinct().ToList();
        var systems = report.Places.Select(place => place.System!.Value).ToList();
        return new IntelItem(
            report.Id, report.Time.ToLocalTime().ToString("t", Strings.Culture), report.Channel, report.Sender,
            systems.Count == 0 ? null : string.Join(", ", report.Places.Select(place => NameOf(place.System!.Value) + (place.IsGuess ? "?" : ""))),
            near is { } nearest ? Strings.Format(Strings.JumpsFrom, nearest.Jumps, nearest.Name) : null,
            StateOf(report), !report.IsQuestion && !report.IsClear, report.IsClear, report.IsOld,
            [.. report.Messages.Select(WordsOf)],
            new RelayCommand(() => Show(systems[0]), () => systems.Count > 0),
            links.Count == 0 ? null : new AsyncRelayCommand(() => OpenAsync(links)));
    }

    private async Task OpenAsync(IReadOnlyList<Uri> links)
    {
        foreach (var link in links)
        {
            await _services.OpenAsync(link);
        }
    }

    private void Show(SystemId system) => _navigation.ShowSystem(system);

    private string NameOf(SystemId system) => _maps.Data[system].Name.In(_maps.Language);
}

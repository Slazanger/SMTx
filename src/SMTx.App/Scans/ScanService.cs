using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Diagnostics;
using SMTx.App.Live;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Core.Characters;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Core.Scans;
using SMTx.Core.Sovereignty;
using SMTx.Eve.Pilots;
using SMTx.Eve.Web;

namespace SMTx.App.Scans;

/// <summary>A list of pilots that the player copied from a chat.</summary>
/// <param name="Names">How many names were on it.</param>
/// <param name="Found">Null while EVE is asked who they are, or if it did not answer.</param>
public sealed record PastedPilots(DateTimeOffset Time, ImmutableArray<string> Names, PilotSearch.Found? Found = null);

/// <summary>
/// Reads what the player copied in the game: signatures, a directional scan or a list of pilots. It looks at the clipboard only when the player asks. It outlives the
/// shell, so that a language change does not end a search. Use it on the UI thread.
/// </summary>
public sealed class ScanService : IDisposable
{
    /// <summary>Pilots to ask zKillboard about with one click. It takes over a minute.</summary>
    public const int MostRecords = 50;

    private readonly WorldData _world;
    private readonly LiveData _live;
    private readonly Situation _situation;
    private readonly Navigation _navigation;
    private readonly ISystemServices _services;
    private readonly Action<Action> _onUiThread;
    private readonly PilotSearch? _search;
    private readonly PilotRecords? _records;
    // Not disposed: they have no timers, and a click can come while the last answer is on its way to the UI thread.
    private CancellationTokenSource? _searching, _looking;
    private FrozenSet<string> _onList = [];
    private bool _disposed;

    /// <param name="onUiThread">Runs something on the UI thread, soon.</param>
    public ScanService(MapData map, LiveData live, WorldData world, Situation situation, Navigation navigation, ISystemServices services, TimeProvider time, Action<Action> onUiThread, string? folder)
    {
        (_live, _world, _situation, _navigation, _services, _onUiThread) = (live, world, situation, navigation, services, onUiThread);
        Names = new SystemNames(map);
        Signatures = new SignatureBook(folder);
        _search = world.Esi is { } esi ? new PilotSearch(esi) : null;
        _records = world is { Web: { } web, IsWebPage: false } ? new PilotRecords(web, time) : null;
        Pilots = new PilotBook(folder, _records);
        Signatures.Changed += Tell;
    }

    public event Action? Changed;

    public SignatureBook Signatures { get; }

    public SystemNames Names { get; }

    public DirectionalScan? Scan { get; private set; }

    public DateTimeOffset ScanTime { get; private set; }

    public PastedPilots? Local { get; private set; }

    /// <summary>What is known about pilots, whoever they are.</summary>
    public PilotBook Pilots { get; }

    /// <summary>EVE is asked who the pilots are.</summary>
    public bool IsSearching => _searching is not null;

    /// <summary>zKillboard is asked about the pilots, one after another.</summary>
    public bool IsLooking => _looking is not null;

    /// <summary>What the last thing the player did came to, if there is something to say.</summary>
    public string? News { get; private set; }

    /// <summary>The system that signatures belong to: the selected one, or else where the active character is.</summary>
    public SystemId? System => _navigation.Selected ?? _live.ActiveCharacter?.System;

    /// <summary>Pilots without a record yet that are worth one: not friends, and not the player's own characters.</summary>
    public ImmutableArray<Pilot> ToLookUp => _records is null ? [] :
    [
        .. (Local?.Found?.Pilots ?? []).Where(pilot => RecordOf(pilot.Id) is null && !IsFriend(pilot)),
    ];

    /// <summary>Notes something about a pilot, or takes the note back.</summary>
    public void Tag(CharacterId pilot, PilotTags tag, bool isOn)
    {
        var tags = Pilots.TagsOf(pilot);
        Pilots.Tag(pilot, isOn ? tags | tag : tags & ~tag);
        Tell();
    }

    public PilotRecord? RecordOf(CharacterId pilot) => _records?.Find(pilot);

    /// <summary>The character whose standings count for the list: one of the player's own that is on it, because a list of a system holds the one who copied it. The active one if none is.</summary>
    public string? Judge
    {
        get
        {
            var own = _live.Characters.Select(character => character.Name).Where(_onList.Contains).OrderByDescending(name => name == _live.Active).ToList();
            return own.Count == 0 ? _situation.Judge : own.Find(name => _situation.OpinionOf(name)?.Standings is not null) ?? own[0];
        }
    }

    /// <summary>What <see cref="Judge"/> thinks of a pilot.</summary>
    public StandingLevel StandingOf(Pilot pilot) => Standings.LevelOf(_situation.OpinionOf(Judge)?.Standings?.Of(pilot.Affiliation.Alliance, pilot.Affiliation.Corporation));

    /// <summary>Somebody with a good standing, or one of the player's own characters.</summary>
    public bool IsFriend(Pilot pilot) => StandingOf(pilot) is StandingLevel.Good or StandingLevel.Excellent || _live.Characters.Any(own => own.Name == pilot.Name);

    /// <summary>Reads the clipboard and shows the panel for what is in it.</summary>
    public async Task PasteAsync()
    {
        string? text = await _services.ReadClipboardAsync();
        if (string.IsNullOrWhiteSpace(text))
        {
            Say(Strings.PasteEmpty);
            return;
        }

        var lines = SignatureText.Read(text, out int anomalies);
        if (lines.Length + anomalies > 0)
        {
            TakeSignatures(lines, anomalies);
        }
        else if (HubText.Read(text, Names) is { IsSure: true } hubs)
        {
            TakeHubs(hubs);
        }
        else if (DirectionalScan.Read(text, _world.Ships) is { } scan)
        {
            (Scan, ScanTime) = (scan, _world.Now);
            Say(null);
            _navigation.ShowPanel(PilotsViewModel.PanelId);
        }
        else if (LocalList.Read(text) is { IsEmpty: false } names)
        {
            _navigation.ShowPanel(PilotsViewModel.PanelId);
            await FindPilotsAsync(names);
        }
        else
        {
            Say(Strings.PasteUnknown);
        }
    }

    /// <summary>Asks zKillboard about the next pilots. Those it was asked about before are left out.</summary>
    public async Task LookUpAsync()
    {
        if (_records is null || IsLooking || ToLookUp is not { IsEmpty: false } pilots)
        {
            return;
        }

        var cancel = _looking = new CancellationTokenSource();
        Say(null);
        string? news = null;
        try
        {
            await _records.LoadAsync(pilots.Take(MostRecords).Select(pilot => pilot.Id), () => _onUiThread(Tell), cancel.Token);
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
        }
        catch (SourceException error)
        {
            Trace.TraceWarning($"Looking up pilots: {error.Message}");
            news = error.RetryAt is { } until ? Strings.Format(Strings.PilotsPause, WorldText.Eve(until)) : Strings.Format(Strings.PilotsProblem, error.Message);
        }

        _onUiThread(() =>
        {
            _looking = null;
            Pilots.Save();
            Say(news);
        });
    }

    public void StopLooking() => _looking?.Cancel();

    public void Dispose()
    {
        _disposed = true;
        _searching?.Cancel();
        _looking?.Cancel();
    }

    private void TakeSignatures(ImmutableArray<SignatureLine> lines, int anomalies)
    {
        _navigation.ShowPanel(SignaturesViewModel.PanelId);
        if (lines.IsEmpty)
        {
            // Not a new list: everything the player has would seem to be gone.
            Say(Strings.PasteOnlyAnomalies);
        }
        else if (System is not { } system)
        {
            Say(Strings.PasteNoSystem);
        }
        else
        {
            var before = Signatures.Of(system);
            News = Strings.Format(Strings.SignaturesPasted, lines.Length, lines.Count(line => before.Signatures.All(signature => signature.Id != line.Id)));
            Signatures.Put(system, before.With(lines, _world.Now));
        }
    }

    private void TakeHubs(HubText.Found hubs)
    {
        _navigation.ShowPanel(HubsViewModel.PanelId);
        var systems = hubs.Systems;
        if (!hubs.Loose.IsEmpty)
        {
            if (System is not { } system)
            {
                Say(Strings.HubsNoSystem);
                return;
            }

            systems = systems.SetItem(system, hubs.Loose);
        }

        _world.Hubs.Put(systems);
        Say(hubs.Unknown.IsEmpty ? Strings.Format(Strings.HubsPasted, systems.Count) : $"{Strings.Format(Strings.HubsPasted, systems.Count)}\n{Strings.Format(Strings.HubsNotRead, string.Join(", ", hubs.Unknown))}");
    }

    private async Task FindPilotsAsync(ImmutableArray<string> names)
    {
        _searching?.Cancel();
        _looking?.Cancel();
        var pasted = Local = new PastedPilots(_world.Now, names);
        _onList = names.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
        if (_search is null)
        {
            Say(Strings.LensNoInternet);
            return;
        }

        var cancel = _searching = new CancellationTokenSource();
        Say(null);
        string? news = null;
        try
        {
            pasted = pasted with { Found = await _search.FindAsync(names, cancel.Token) };
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            return; // for a newer list
        }
        catch (SourceException error)
        {
            Trace.TraceWarning($"Finding pilots: {error.Message}");
            news = Strings.Format(Strings.PilotsProblem, error.Message);
        }

        _onUiThread(() =>
        {
            if (_searching == cancel)
            {
                (_searching, Local) = (null, pasted);
                Say(news);
            }
        });
    }

    private void Say(string? news)
    {
        News = news;
        Tell();
    }

    private void Tell()
    {
        if (!_disposed)
        {
            Changed?.Invoke();
        }
    }
}

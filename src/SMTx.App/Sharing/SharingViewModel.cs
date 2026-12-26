using System.Collections.Immutable;
using System.Diagnostics;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Scans;
using SMTx.App.Settings;
using SMTx.App.World;
using SMTx.Core.Scans;

namespace SMTx.App.Sharing;

/// <summary>One thing that a file or SMT has, which the player can leave out.</summary>
/// <param name="take">Takes it over.</param>
public sealed partial class ImportPart(string name, string detail, Action take) : ObservableObject
{
    public string Name => name;

    public string Detail => detail;

    [ObservableProperty]
    public partial bool IsOn { get; set; } = true;

    public void Take() => take();
}

/// <summary>Gives a setup to others, and takes one over from them or from SMT. Nothing changes before the player has seen what there is.</summary>
public sealed partial class SharingViewModel : PanelViewModel
{
    public const string PanelId = "sharing";

    // The game itself forgets a signature after some days.
    private static readonly TimeSpan OldestSignature = TimeSpan.FromDays(5);

    private readonly MapWorkspace _maps;
    private readonly ScanService _scans;
    private readonly WorldData _world;
    private readonly SettingsService _settings;
    private readonly ISystemServices _services;
    private readonly CancellationTokenSource _closing = new();

    public SharingViewModel(string id, MapWorkspace maps, ScanService scans, WorldData world, SettingsService settings, ISystemServices services, Platform platform)
        : base(id)
    {
        (_maps, _scans, _world, _settings, _services) = (maps, scans, world, settings, services);
        SmtFolder = platform.FindSmt?.Invoke();
        OnDispose(_closing.Cancel);
    }

    public static PanelInfo Info(MapWorkspace maps, ScanService scans, WorldData world, SettingsService settings, ISystemServices services, Platform platform) => new(
        PanelId, () => Strings.PanelSharing, Icons.Sharing, id => new SharingViewModel(id, maps, scans, world, settings, services, platform));

    [ObservableProperty]
    public partial bool Lenses { get; set; } = true;

    [ObservableProperty]
    public partial bool Rules { get; set; } = true;

    [ObservableProperty]
    public partial bool Channels { get; set; } = true;

    /// <summary>Off at first: they can say where the player lives.</summary>
    [ObservableProperty]
    public partial bool Bookmarks { get; set; }

    /// <summary>What happened last.</summary>
    [ObservableProperty]
    public partial string? News { get; private set; }

    /// <summary>What was found. Empty until the player opened something.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasParts))]
    public partial ImmutableArray<ImportPart> Parts { get; private set; } = [];

    public bool HasParts => !Parts.IsEmpty;

    /// <summary>Where SMT keeps its files. Null if it was not found.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSmt))]
    public partial string? SmtFolder { get; private set; }

    public bool HasSmt => SmtFolder is not null;

    [RelayCommand]
    private async Task Save()
    {
        string text = SharedSetup.Of(_settings.Current, Lenses, Rules, Channels, Bookmarks).Write();
        try
        {
            if (await _services.SaveFileAsync(Strings.SharingSave, "smtx-setup.json", text))
            {
                News = Strings.SharingSaved;
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"A shared setup cannot be saved: {error.Message}");
            News = Strings.Format(Strings.SharingNotSaved, error.Message);
        }
    }

    [RelayCommand]
    private async Task Open()
    {
        try
        {
            if (await _services.OpenFileAsync(Strings.SharingOpen, SharedSetup.MostBytes) is { } text)
            {
                var setup = SharedSetup.Read(text, _maps.Data);
                Show(PartsOf(setup), null);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            Trace.TraceWarning($"A shared setup cannot be read: {error.Message}");
            (Parts, News) = ([], Strings.Format(Strings.SharingNotRead, error.Message));
        }
    }

    [RelayCommand]
    private async Task ChooseSmt()
    {
        if (await _services.PickFolderAsync(Strings.SmtChoose, SmtFolder) is { } folder)
        {
            SmtFolder = folder;
            await LookAtSmt();
        }
    }

    [RelayCommand]
    private async Task LookAtSmt()
    {
        if (SmtFolder is not { } folder)
        {
            return;
        }

        try
        {
            var smt = await Task.Run(() => Sharing.SmtFolder.Read(folder, _scans.Names, _closing.Token), _closing.Token);
            string[] news = [.. smt.Problems, .. smt.Unknown.IsEmpty ? [] : (string[])[Strings.Format(Strings.SmtUnknown, string.Join(", ", smt.Unknown.Take(20)))]];
            Show(PartsOf(smt), news.Length > 0 ? string.Join('\n', news) : null);
        }
        catch (OperationCanceledException)
        {
            // The panel is gone.
        }
    }

    [RelayCommand]
    private void Take()
    {
        var wanted = Parts.Where(part => part.IsOn).ToList();
        foreach (var part in wanted)
        {
            part.Take();
        }

        (Parts, News) = ([], Strings.Format(Strings.SharingTaken, string.Join(", ", wanted.Select(part => part.Name))));
    }

    [RelayCommand]
    private void Forget() => (Parts, News) = ([], null);

    private void Show(IEnumerable<ImportPart> parts, string? news)
    {
        Parts = [.. parts];
        News = Parts.IsEmpty ? string.Join('\n', new[] { Strings.SharingNothing, news }.OfType<string>()) : news;
    }

    private IEnumerable<ImportPart> PartsOf(SharedSetup setup)
    {
        if (setup.Lenses is { Count: > 0 } lenses)
        {
            yield return Part(Strings.OwnLenses, string.Join(", ", lenses.Select(lens => lens.Name)), s => s.WithLenses(lenses));
        }

        if (setup.Rules is { Count: > 0 } rules)
        {
            yield return Part(Strings.SharingRules, Strings.Format(Strings.SharingCount, rules.Count), s => s.WithRules(rules));
        }

        if ((setup.Channels ?? []).Concat(setup.ClearWords ?? []).Concat(setup.Ignored ?? []).ToList() is { Count: > 0 } words)
        {
            yield return Part(Strings.SharingChannels, string.Join(", ", words), s => s.WithWords(setup.Channels ?? [], setup.ClearWords ?? [], setup.Ignored ?? []));
        }

        if (setup.Bookmarks is { Count: > 0 } bookmarks)
        {
            yield return Part(Strings.PanelBookmarks, Strings.Format(Strings.SharingCount, bookmarks.Count), s => s.WithBookmarks(bookmarks));
        }
    }

    private IEnumerable<ImportPart> PartsOf(SmtFolder smt)
    {
        if (!smt.Config.IsEmpty)
        {
            yield return Part(Strings.SmtLook, Strings.SmtLookDetail, s => s.WithLook(smt));
            yield return Part(Strings.SharingRules, SmtImport.NeedsZones(smt) ? $"{Strings.SmtAlertsDetail}\n{Strings.SmtZones}" : Strings.SmtAlertsDetail, s => s.WithAlerts(smt));
            yield return Part(Strings.PanelOverlay, Strings.SmtOverlayDetail, s => s.WithOverlay(smt));
        }

        if (!smt.Colours.IsEmpty)
        {
            yield return Part(Strings.ColoursSection, Strings.SmtColoursDetail, s => s.WithColours(smt));
        }

        if (smt.Config.GetValueOrDefault("CustomEveLogFolderLocation") is { Length: > 0 } logs && Directory.Exists(logs))
        {
            yield return Part(Strings.PanelSetup, logs, s => s with { Logs = (s.Logs ?? new()) with { Folder = logs } });
        }

        if ((smt.Channels ?? []).Concat(smt.ClearWords ?? []).Concat(smt.Ignored ?? []).ToList() is { Count: > 0 } words)
        {
            yield return Part(Strings.SharingChannels, string.Join(", ", words), s => s.WithWords(smt.Channels ?? [], smt.ClearWords ?? [], smt.Ignored ?? []));
        }

        if (!smt.Bridges.IsEmpty)
        {
            yield return Part(Strings.SmtBridges, Strings.Format(Strings.SharingCount, smt.Bridges.Length / 2), s => s.WithBridges(smt, _maps.Data));
        }

        if (!smt.Beacons.IsEmpty)
        {
            yield return Part(Strings.SmtBeacons, Strings.Format(Strings.SharingCount, smt.Beacons.Length), s => s.WithBeacons(smt));
        }

        if (!smt.Hubs.IsEmpty)
        {
            yield return new ImportPart(Strings.LensUpgrades, Strings.Format(Strings.SharingCount, smt.Hubs.Count), () => _world.Hubs.Put(smt.Hubs));
        }

        var oldest = _world.Now - OldestSignature;
        var signatures = smt.Signatures.Select(system => (system.Key, Lines: system.Value.Where(signature => signature.Found > oldest).ToList())).Where(system => system.Lines.Count > 0).ToList();
        if (signatures.Count > 0)
        {
            yield return new ImportPart(Strings.PanelSignatures, Strings.Format(Strings.SharingCount, signatures.Sum(system => system.Lines.Count)), () => _scans.Signatures.Put(signatures.Select(system =>
            {
                // What the player pasted here is newer.
                var here = _scans.Signatures.Of(system.Key);
                var all = here.Signatures.Concat(system.Lines).DistinctBy(signature => signature.Id).OrderBy(signature => signature.Id, StringComparer.Ordinal).ToImmutableArray();
                return KeyValuePair.Create(system.Key, new SystemSignatures(here.Signatures.IsEmpty ? system.Lines.Min(signature => signature.Seen) : here.Pasted, all));
            })));
        }
    }

    private ImportPart Part(string name, string detail, Func<AppSettings, AppSettings> change) => new(name, detail, () => _settings.Change(change));
}

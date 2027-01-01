using System.Collections.Immutable;
using SMTx.App.Live;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Core.Scans;
using SMTx.Core.Sovereignty;

namespace SMTx.App.Scans;

/// <summary>
/// Reads signatures or Sovereignty Hub upgrades that the player copied in the game. It only looks at the clipboard when the player asks. Use it on the UI thread.
/// </summary>
public sealed class ScanService
{
    private readonly WorldData _world;
    private readonly LiveData _live;
    private readonly Navigation _navigation;
    private readonly ISystemServices _services;

    /// <param name="folder">Null keeps everything in memory.</param>
    public ScanService(MapData map, LiveData live, WorldData world, Navigation navigation, ISystemServices services, string? folder)
    {
        (_live, _world, _navigation, _services) = (live, world, navigation, services);
        Names = new SystemNames(map);
        Signatures = new SignatureBook(folder);
        Signatures.Changed += RaiseChanged;
    }

    public event Action? Changed;

    public SignatureBook Signatures { get; }

    public SystemNames Names { get; }

    /// <summary>The result of the player's last action, if there is something to report.</summary>
    public string? News { get; private set; }

    /// <summary>The system that signatures belong to: the selected one, or otherwise the active character's location.</summary>
    public SystemId? System => _navigation.Selected ?? _live.ActiveCharacter?.System;

    /// <summary>Reads the clipboard and shows the panel for its contents.</summary>
    public async Task PasteAsync()
    {
        string? text = await _services.ReadClipboardAsync();
        if (string.IsNullOrWhiteSpace(text))
        {
            SetMessage(Strings.PasteEmpty);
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
        else
        {
            SetMessage(Strings.PasteUnknown);
        }
    }

    private void TakeSignatures(ImmutableArray<SignatureLine> lines, int anomalies)
    {
        _navigation.ShowPanel(SignaturesViewModel.PanelId);
        if (lines.IsEmpty)
        {
            // Do not treat this as a new list: everything the player has would appear to be gone.
            SetMessage(Strings.PasteOnlyAnomalies);
        }
        else if (System is not { } system)
        {
            SetMessage(Strings.PasteNoSystem);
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
                SetMessage(Strings.HubsNoSystem);
                return;
            }

            systems = systems.SetItem(system, hubs.Loose);
        }

        _world.Hubs.Put(systems);
        SetMessage(hubs.Unknown.IsEmpty ? Strings.Format(Strings.HubsPasted, systems.Count) : $"{Strings.Format(Strings.HubsPasted, systems.Count)}\n{Strings.Format(Strings.HubsNotRead, string.Join(", ", hubs.Unknown))}");
    }

    private void SetMessage(string? news)
    {
        News = news;
        RaiseChanged();
    }

    private void RaiseChanged() => Changed?.Invoke();
}

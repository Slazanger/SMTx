using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Core.Scans;

namespace SMTx.App.Scans;

/// <summary>The signatures of one system, from the game's probe scanner.</summary>
public sealed partial class SignaturesViewModel : PanelViewModel
{
    public const string PanelId = "signatures";

    private const int SecondsBetweenChecks = 30;

    private readonly ScanService _scans;
    private readonly LiveData _live;
    private readonly MapWorkspace _maps;
    private readonly Navigation _navigation;
    private readonly SystemActions _actions;
    private int _untilCheck;

    public SignaturesViewModel(string id, ScanService scans, LiveData live, MapWorkspace maps, Navigation navigation, SystemActions actions)
        : base(id)
    {
        (_scans, _live, _maps, _navigation, _actions) = (scans, live, maps, navigation, actions);
        scans.Changed += Refresh;
        navigation.SelectionChanged += Refresh;
        live.CharactersChanged += Refresh;
        live.Ticked += OnTicked;
        OnDispose(() =>
        {
            scans.Changed -= Refresh;
            navigation.SelectionChanged -= Refresh;
            live.CharactersChanged -= Refresh;
            live.Ticked -= OnTicked;
        });
        Refresh();
    }

    public static PanelInfo Info(AppServices app, SystemActions actions) => new(
        PanelId, () => Strings.PanelSignatures, Icons.Signatures, id => new SignaturesViewModel(id, app.Scans, app.Live, app.Maps, app.Navigation, actions));

    /// <summary>The system these signatures belong to. Pasted signatures are added to it, so it is shown at the top.</summary>
    [ObservableProperty]
    public partial string Title { get; private set; } = "";

    [ObservableProperty]
    public partial string? News { get; private set; }

    /// <summary>Says that the active character is in a different system from the one shown. Null otherwise.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsElsewhere))]
    public partial string? Elsewhere { get; private set; }

    public bool IsElsewhere => Elsewhere is not null;

    [ObservableProperty]
    public partial IReadOnlyList<Row> Items { get; private set; } = [];

    /// <summary>Shows what to do while there are no signatures.</summary>
    [ObservableProperty]
    public partial bool IsEmpty { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasGone))]
    public partial string? Gone { get; private set; }

    public bool HasGone => Gone is not null;

    /// <summary>Other systems that have signatures.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOthers))]
    public partial IReadOnlyList<Row> Others { get; private set; } = [];

    public bool HasOthers => Others.Count > 0;

    [RelayCommand]
    private Task Paste() => _scans.PasteAsync();

    [RelayCommand]
    private void GoToCharacter()
    {
        if (_live.ActiveCharacter?.System is { } system)
        {
            _navigation.ShowSystem(system);
        }
    }

    [RelayCommand]
    private Task Copy() => _scans.System is { } system ? _actions.CopyAsync(SignatureText.Write(_scans.Signatures.Of(system).Signatures), Strings.PanelSignatures) : Task.CompletedTask;

    [RelayCommand]
    private void RemoveGone() => Change(signatures => signatures.WithoutGone());

    [RelayCommand]
    private void Clear() => Change(_ => SystemSignatures.Empty);

    private void Change(Func<SystemSignatures, SystemSignatures> change)
    {
        if (_scans.System is { } system)
        {
            _scans.Signatures.Put(system, change(_scans.Signatures.Of(system)));
        }
    }

    private void OnTicked()
    {
        if (--_untilCheck <= 0 && IsShown)
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        _untilCheck = SecondsBetweenChecks;
        var system = _scans.System;
        var signatures = system is { } id ? _scans.Signatures.Of(id) : SystemSignatures.Empty;
        Title = system is { } shown ? _maps.Name(shown) : Strings.NoSystem;
        News = _scans.Signatures.Problem ?? _scans.News;
        Elsewhere = _live.ActiveCharacter is { System: { } at } character && at != system ? Strings.Format(Strings.SignaturesElsewhere, character.Name, _maps.Name(at)) : null;
        Items = [.. signatures.Signatures.Select(signature => Make(signature, signatures.IsGone(signature)))];
        IsEmpty = Items.Count == 0;
        int gone = signatures.Signatures.Count(signatures.IsGone);
        Gone = gone > 0 ? Strings.Format(Strings.SignaturesRemoveGone, gone) : null;
        Others =
        [
            .. _scans.Signatures.Systems.Where(other => other.Key != system).OrderByDescending(other => other.Value.Pasted).Select(other => new Row(
                _maps.Name(other.Key), Strings.Format(Strings.SignaturesCount, other.Value.Signatures.Length, other.Value.Signatures.Count(signature => signature.Kind == SignatureKind.Wormhole)),
                ColourOf(SignatureKind.Unknown), new RelayCommand(() => _navigation.ShowSystem(other.Key)), Ago(other.Value.Pasted))),
        ];
    }

    private Row Make(Signature signature, bool isGone) => new(
        $"{signature.Id} · {(signature.Type.Length > 0 ? signature.Type : Strings.SignatureUnknown)}", signature.Name, ColourOf(signature.Kind),
        new AsyncRelayCommand(() => _actions.CopyAsync(signature.Id)), isGone ? $"{Ago(signature.Found)} · {Strings.SignatureGone}" : Ago(signature.Found),
        Strings.Remove, new RelayCommand(() => Change(signatures => signatures.Without(signature.Id))));

    private string Ago(DateTimeOffset time) => Strings.Format(Strings.TimeAgo, WorldText.Length(_live.Now - time));

    /// <summary>SMT's colours, slightly stronger. The text gives the same information.</summary>
    internal static SKColor ColourOf(SignatureKind kind) => kind switch
    {
        SignatureKind.Wormhole => new(0xFF2FB7FF),
        SignatureKind.Relic => new(0xFFFFD34D),
        SignatureKind.Data => new(0xFF9AC8E8),
        SignatureKind.Gas => new(0xFF7CE08A),
        SignatureKind.Combat => new(0xFFFF7358),
        SignatureKind.Ore => new(0xFFC9A27A),
        _ => new(0xFF8A95A3),
    };
}

using System.Collections.Immutable;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;
using SMTx.App.Panels;
using SMTx.App.Resources;

namespace SMTx.App.Overlay;

/// <summary>An overlay that is open or can be opened.</summary>
public sealed record OverlayItem(string Name, string ActionText, bool IsOpen, IRelayCommand Toggle);

/// <summary>Opens and closes overlays, and always offers a way to make them take clicks again.</summary>
public sealed partial class OverlaysViewModel : PanelViewModel
{
    public const string PanelId = "overlay";

    private readonly OverlayService _overlays;
    private readonly LiveData _live;
    private readonly Navigation _navigation;
    private string _shown = "";

    public OverlaysViewModel(string id, OverlayService overlays, LiveData live, Navigation navigation)
        : base(id)
    {
        (_overlays, _live, _navigation) = (overlays, live, navigation);
        overlays.Changed += Refresh;
        live.CharactersChanged += Refresh;
        OnDispose(() =>
        {
            overlays.Changed -= Refresh;
            live.CharactersChanged -= Refresh;
        });
        Refresh();
    }

    /// <summary>The overlay of the active character, followed by one for each character.</summary>
    public ImmutableArray<OverlayItem> Items { get; private set; } = [];

    public bool CanClickThrough => _overlays.Support.ClickThrough;

    public bool HasOpen => !_overlays.OpenKeys.IsEmpty;

    public bool IsClickThrough
    {
        get => _overlays.IsClickThrough;
        set => _overlays.SetClickThrough(value);
    }

    /// <summary>How to toggle click-through with the hotkey, or why the hotkey does not work.</summary>
    public string KeysText => !CanClickThrough ? Strings.OverlayCannotThrough
        : !_overlays.Support.Hotkey ? Strings.OverlayNoKeys
        : _overlays.IsHotkeyTaken ? Strings.OverlayKeysTaken : Strings.OverlayKeys;

    public bool MayNotStayOnTop => !_overlays.Support.StaysOnTop;

    public static PanelInfo Info(OverlayService overlays, LiveData live, Navigation navigation) => new(
        PanelId, () => Strings.PanelOverlay, Icons.Overlay, id => new OverlaysViewModel(id, overlays, live, navigation), Capabilities.Overlays, SuitsSmallScreen: false);

    [RelayCommand]
    private void OpenOptions() => _navigation.ShowOptions(OverlayOptionsViewModel.PanelId);

    private void Refresh()
    {
        // Characters move all the time, but the list stays the same, and a button must not disappear while it is being pressed.
        string[] keys = [OverlayService.Active, .. _live.Characters.Select(character => character.Name).Union(_overlays.OpenKeys.Where(key => key != OverlayService.Active))];
        string shown = string.Join('\n', keys.Select(key => $"{key}{_overlays.IsOpen(key)}"));
        if (shown != _shown)
        {
            _shown = shown;
            Items =
            [
                .. keys.Select(key => new OverlayItem(
                    key.Length == 0 ? Strings.OverlayOfActive : key, _overlays.IsOpen(key) ? Strings.OverlayClose : Strings.OverlayOpen, _overlays.IsOpen(key), new RelayCommand(() => _overlays.Toggle(key)))),
            ];
        }

        OnPropertyChanged(string.Empty);
    }
}

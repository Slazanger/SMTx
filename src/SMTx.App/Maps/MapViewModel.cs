using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.Map;

namespace SMTx.App.Maps;

/// <summary>One map panel: its layout and where it looks. What is selected is shared with the rest of the app.</summary>
public sealed partial class MapViewModel : PanelViewModel
{
    private const float ZoomStep = 1.6f;
    private readonly MapWorkspace _maps;

    public MapViewModel(string id, MapWorkspace maps, SystemActions actions, bool canFollow)
        : base(id)
    {
        _maps = maps;
        Actions = actions;
        CanFollow = canFollow;
        Navigator = maps.Map(id);
        maps.ThemeChanged += OnThemeChanged;
        Navigator.FollowingChanged += OnFollowingChanged;
        OnDispose(() =>
        {
            maps.ThemeChanged -= OnThemeChanged;
            Navigator.FollowingChanged -= OnFollowingChanged;
        });

        void OnFollowingChanged() => OnPropertyChanged(nameof(IsFollowing));
        void OnThemeChanged() => OnPropertyChanged(nameof(Theme));
    }

    public static PanelInfo Info(MapWorkspace maps, SystemActions actions, bool canFollow) => new(
        MapWorkspace.PanelId, () => Strings.PanelMap, Icons.Map, id => new MapViewModel(id, maps, actions, canFollow), IsMain: true, CanHaveSeveral: true);

    public MapNavigator Navigator { get; }

    /// <summary>What can be done with the selected system. The right-click menu shows these.</summary>
    public SystemActions Actions { get; }

    public MapTheme Theme => _maps.Theme;

    public bool IsSchematic
    {
        get => Navigator.LayoutKind == LayoutKind.Schematic;
        set => SwitchTo(value ? LayoutKind.Schematic : LayoutKind.Geographic);
    }

    public bool IsGeographic
    {
        get => !IsSchematic;
        set => IsSchematic = !value;
    }

    /// <summary>The map moves along with the active character.</summary>
    public bool IsFollowing
    {
        get => Navigator.IsFollowing;
        set => Navigator.IsFollowing = value;
    }

    /// <summary>Only where the app can know where a character is.</summary>
    public bool CanFollow { get; }

    /// <summary>The player used this map last.</summary>
    public bool IsActive => _maps.Active == Id;

    /// <summary>Tells the app that this is the map the player is using.</summary>
    public void Activate() => _maps.Activate(Id);

    [RelayCommand]
    private void ZoomIn() => Navigator.ZoomBy(ZoomStep, Middle);

    [RelayCommand]
    private void ZoomOut() => Navigator.ZoomBy(1 / ZoomStep, Middle);

    [RelayCommand]
    private void ShowAll() => Navigator.ShowAll();

    private SKPoint Middle => new(Navigator.View.Width / 2, Navigator.View.Height / 2);

    private void SwitchTo(LayoutKind kind)
    {
        Navigator.SwitchTo(kind);
        OnPropertyChanged(nameof(IsSchematic));
        OnPropertyChanged(nameof(IsGeographic));
    }
}

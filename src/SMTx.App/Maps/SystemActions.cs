using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Resources;
using SMTx.Core.Maps;

namespace SMTx.App.Maps;

/// <summary>
/// What a player can do with the selected system. The right-click menu and the details panel offer the same list, so that
/// nothing needs a right button.
/// </summary>
public sealed partial class SystemActions : ObservableObject, IDisposable
{
    private readonly MapWorkspace _maps;
    private readonly Navigation _navigation;
    private readonly ISystemServices _services;
    private readonly Action<string> _notify;

    public SystemActions(MapWorkspace maps, Navigation navigation, ISystemServices services, Action<string> notify)
    {
        (_maps, _navigation, _services, _notify) = (maps, navigation, services, notify);
        navigation.SelectionChanged += OnSelectionChanged;
    }

    /// <summary>The name of the selected system, or an empty text.</summary>
    public string Name => System?.Name.In(_maps.Language) ?? "";

    private SolarSystem? System => _navigation.Selected is { } id ? _maps.Data.Find(id) : null;

    private bool HasSystem => System is not null;

    // Always in English, as in SMT: other tools and most players do not know the translated names.
    [RelayCommand(CanExecute = nameof(HasSystem))]
    private Task CopyName() => CopyAsync(System!.Name.English);

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private Task CopyInGameLink() => CopyAsync(SystemLinks.InGame(System!));

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private Task OpenDotlan() => OpenAsync(SystemLinks.Dotlan(System!, _maps.Data[System!.Region]));

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private Task OpenZKillboard() => OpenAsync(SystemLinks.ZKillboard(System!.Id));

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private void ShowOnMap() => _navigation.ShowSystem(System!.Id);

    [RelayCommand(CanExecute = nameof(HasSystem))]
    private void ShowInUniverse() => _navigation.ShowInUniverse(System!.Id);

    public void Dispose() => _navigation.SelectionChanged -= OnSelectionChanged;

    private void OnSelectionChanged()
    {
        OnPropertyChanged(nameof(Name));
        foreach (var command in new IRelayCommand[] { CopyNameCommand, CopyInGameLinkCommand, OpenDotlanCommand, OpenZKillboardCommand, ShowOnMapCommand, ShowInUniverseCommand })
        {
            command.NotifyCanExecuteChanged();
        }
    }

    private async Task CopyAsync(string text)
    {
        if (!await _services.CopyAsync(text))
        {
            _notify(Strings.Format(Strings.NotCopied, text));
        }
    }

    private async Task OpenAsync(Uri page)
    {
        if (!await _services.OpenAsync(page))
        {
            _notify(Strings.Format(Strings.PageNotOpened, page));
        }
    }
}

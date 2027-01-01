using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;

namespace SMTx.App.World;

/// <summary>Every system that the player bookmarked, by name. Bookmarks are edited in the system panel, which opens with a click.</summary>
public sealed partial class BookmarksViewModel : PanelViewModel
{
    public const string PanelId = "bookmarks";

    private readonly LiveData _live;
    private readonly MapWorkspace _maps;
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;

    public BookmarksViewModel(string id, LiveData live, MapWorkspace maps, Navigation navigation, SettingsService settings)
        : base(id)
    {
        (_live, _maps, _navigation, _settings) = (live, maps, navigation, settings);
        settings.Changed += OnSettingsChanged;
        live.CharactersChanged += Refresh;
        OnDispose(() =>
        {
            settings.Changed -= OnSettingsChanged;
            live.CharactersChanged -= Refresh;
        });
        Refresh();

        void OnSettingsChanged(AppSettings before)
        {
            if (before.Bookmarks != settings.Current.Bookmarks)
            {
                Refresh();
            }
        }
    }

    public static PanelInfo Info(AppServices app) => new(
        PanelId, () => Strings.PanelBookmarks, Icons.Bookmarks, id => new BookmarksViewModel(id, app.Live, app.Maps, app.Navigation, app.Settings));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial IReadOnlyList<Row> Items { get; private set; } = [];

    public bool IsEmpty => Items.Count == 0;

    private void Refresh() => Items =
    [
        .. _settings.All().Where(bookmark => _maps.Data.Find(bookmark.Id) is not null).OrderBy(bookmark => _maps.Name(bookmark.Id), StringComparer.Create(Strings.Culture ?? System.Globalization.CultureInfo.CurrentUICulture, true))
            .Select(Make),
    ];

    private Row Make(Bookmark bookmark)
    {
        string region = _maps.Data[_maps.Data[bookmark.Id].Region].Name.In(_maps.Language);
        string? distance = _live.NearestTo(bookmark.Id) is { } near ? Strings.Format(Strings.JumpsFrom, near.Jumps, near.Character.Name) : null;
        return new Row(
            _maps.Name(bookmark.Id), string.Join('\n', new[] { bookmark.Note?.Trim(), bookmark.Alerts ? Strings.BookmarkAlertsOn : null }.Where(text => !string.IsNullOrWhiteSpace(text))),
            bookmark.ColourOf(), new RelayCommand(() => _navigation.ShowSystem(bookmark.Id)), distance is null ? region : $"{region} · {distance}",
            Strings.RemoveBookmark, new RelayCommand(() => _settings.Remove(bookmark.Id)));
    }
}

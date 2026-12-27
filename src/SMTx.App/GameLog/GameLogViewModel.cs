using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Characters;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Sources;

namespace SMTx.App.GameLog;

/// <param name="Name">Only events of this character. Null for all.</param>
public sealed record LogCharacterChoice(string? Name, string Text);

/// <param name="Category">Only events of this category. Null for all.</param>
public sealed record LogCategoryChoice(GameLogCategory? Category, string Text);

/// <summary>What the EVE clients wrote in their game logs, the newest first.</summary>
public sealed partial class GameLogViewModel : PanelViewModel
{
    private const int SecondsOfMessage = 3;

    private readonly LiveData _live;
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;
    private readonly SystemActions _actions;
    private readonly GameLogFeed _feed = new();

    /// <summary>Everything that is kept, in the order of <see cref="LiveData.GameLines"/>: the newest last.</summary>
    private readonly List<GameLogItem> _events = [];

    /// <summary>What the player does not want to see until the app ends. Not saved, so that nothing is missing for a reason nobody remembers.</summary>
    private readonly HashSet<string> _hidden = [];

    private GameLogRow? _selected;
    private long _lastId;
    private int _messageFor;
    private bool _changing, _isAtNewest = true;

    /// <param name="actions">For the clipboard.</param>
    public GameLogViewModel(string id, LiveData live, Navigation navigation, SettingsService settings, SystemActions actions)
        : base(id)
    {
        (_live, _navigation, _settings, _actions) = (live, navigation, settings, actions);
        Categories = [new(null, Strings.AnyKind), .. GameLogLook.All.Select(category => new LogCategoryChoice(category, GameLogLook.NameOf(category)))];
        Character = Characters[0];
        Category = Categories[0];
        live.GameLinesChanged += OnLinesChanged;
        live.CharactersChanged += RefreshCharacters;
        live.StatusChanged += OnStatusChanged;
        live.Ticked += OnTicked;
        settings.Changed += OnSettingsChanged;
        OnDispose(() =>
        {
            live.GameLinesChanged -= OnLinesChanged;
            live.CharactersChanged -= RefreshCharacters;
            live.StatusChanged -= OnStatusChanged;
            live.Ticked -= OnTicked;
            settings.Changed -= OnSettingsChanged;
        });
        OnLinesChanged();
        RefreshCharacters();
    }

    /// <summary>The list has to go to its top.</summary>
    public event Action? NewestWanted;

    public static PanelInfo Info(LiveData live, Navigation navigation, SettingsService settings, SystemActions actions) => new(
        "game-log", () => Strings.PanelGameLog, Icons.GameLog, id => new GameLogViewModel(id, live, navigation, settings, actions), Capabilities.ClientLogs);

    /// <summary>The events that the filters let through, the newest first. How they are shown makes no difference to them.</summary>
    public IReadOnlyList<GameLogItem> Items => [.. _events.Where(item => item.IsShown).Reverse()];

    /// <summary>What the list shows: events and groups of them.</summary>
    public ObservableCollection<GameLogRow> Rows => _feed.Rows;

    public GameLogRow? SelectedRow
    {
        get => _selected;
        set
        {
            // The list loses its selection for a moment when the row moves or becomes part of a group.
            if (!_changing && _selected != value)
            {
                _selected = value;
                TellSelection();
            }
        }
    }

    public bool HasSelection => _selected is not null;

    public string Status => SourcesViewModel.TextOf(_live.Status);

    public string StatusIcon => SourcesViewModel.IconOf(_live.Status.State);

    public StatusTone StatusTone => _live.Status.State switch
    {
        SourceState.Live => StatusTone.Good,
        SourceState.Stale => StatusTone.Attention,
        SourceState.Unavailable => StatusTone.Error,
        _ => StatusTone.Idle,
    };

    /// <summary>How many events are kept, and how many of them the filters let through if that is not all.</summary>
    public string Count => _events.Count(item => item.IsShown) is var shown && shown == _events.Count
        ? Strings.Format(Strings.EventCount, shown) : Strings.Format(Strings.EventCountOf, shown, _events.Count);

    /// <summary>Why there is nothing to see. Null if there is something.</summary>
    public string? Empty => Rows.Count > 0 ? null
        : _events.Count > 0 ? Strings.GameLogAllHidden
        : _live.Status.State == SourceState.Live ? Strings.GameLogEmpty
        : Status;

    /// <summary>What the game log has events of, and who else is known.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<LogCharacterChoice> Characters { get; private set; } = [new(null, Strings.AllCharacters)];

    public LogCharacterChoice Character
    {
        get;
        set => Filter(ref field, value, nameof(Character));
    }

    public IReadOnlyList<LogCategoryChoice> Categories { get; }

    public LogCategoryChoice Category
    {
        get;
        set => Filter(ref field, value, nameof(Category));
    }

    public string Search
    {
        get;
        set => Filter(ref field, value, nameof(Search));
    } = "";

    /// <summary>The character or the category leaves something out. They are behind a button when there is no room.</summary>
    public bool HasChoices => Character?.Name is not null || Category?.Category is not null;

    /// <summary>Something that <see cref="ClearFilters"/> takes away.</summary>
    public bool HasFilters => HasChoices || Search.Length > 0 || HasHidden;

    public bool HasHidden => _hidden.Count > 0;

    public bool Detailed
    {
        get => Look.Detailed;
        set => Change(look => look with { Detailed = value });
    }

    // For the two buttons. One that goes up says nothing: the one that goes down does.
    public bool IsCompact
    {
        get => !Detailed;
        set => Detailed = !value && Detailed;
    }

    public bool IsDetailed
    {
        get => Detailed;
        set => Detailed = value || Detailed;
    }

    public bool Group
    {
        get => Look.Group;
        set => Change(look => look with { Group = value });
    }

    public bool HideRoutine
    {
        get => Look.HideRoutine;
        set => Change(look => look with { HideRoutine = value });
    }

    public bool ShowCombat
    {
        get => ShowsCombat(_settings.Current);
        set => _settings.Change(s => s with { Feed = (s.Feed ?? new()) with { ShowCombat = value } });
    }

    public IReadOnlyList<string> Clocks { get; } = [Strings.TimeLocal, Strings.TimeEve];

    public string Clock
    {
        get => Clocks[Look.EveTime ? 1 : 0];
        set
        {
            if (value is not null)
            {
                Change(look => look with { EveTime = value == Clocks[1] });
            }
        }
    }

    /// <summary>The list stays at the newest event. While the player reads further down, it waits.</summary>
    public bool Follow
    {
        get => Look.Follow;
        set => Change(look => look with { Follow = value });
    }

    /// <summary>The newest event is in view. The list tells this.</summary>
    public bool IsAtNewest
    {
        get => _isAtNewest;
        set
        {
            _isAtNewest = value;
            if (value)
            {
                NewCount = 0;
            }
        }
    }

    /// <summary>How many events came above those that the player reads.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNew), nameof(NewText))]
    public partial int NewCount { get; private set; }

    public bool HasNew => NewCount > 0;

    public string NewText => Strings.Format(Strings.NewEvents, NewCount);

    /// <summary>What a command did, for a moment. Null for nothing.</summary>
    [ObservableProperty]
    public partial string? Message { get; private set; }

    public string OnlyCharacterText => Strings.Format(Strings.OnlyNamed, _selected?.Newest.Character);

    public string OnlyCategoryText => Strings.Format(Strings.OnlyNamed, _selected?.Newest.CategoryName);

    private GameLogSettings Look => LookOf(_settings.Current);

    public void Toggle(GameLogGroup group) => Update(() => _feed.Toggle(group));

    private static GameLogSettings LookOf(AppSettings settings) => settings.GameLog ?? new();

    private static bool ShowsCombat(AppSettings settings) => (settings.Feed ?? new()).ShowCombat;

    [RelayCommand]
    private void OpenOptions() => _navigation.ShowOptions(GameLogOptionsViewModel.PanelId);

    /// <summary>Empties the list. The files of EVE stay as they are.</summary>
    [RelayCommand]
    private void Clear() => _live.ClearGameLines();

    [RelayCommand]
    private void ShowNewest()
    {
        IsAtNewest = true;
        NewestWanted?.Invoke();
    }

    [RelayCommand]
    private void ClearFilters()
    {
        _hidden.Clear();
        (Character, Category, Search) = (Characters[0], Categories[0], "");
        Rebuild();
    }

    [RelayCommand]
    private void ShowHidden()
    {
        _hidden.Clear();
        Rebuild();
    }

    [RelayCommand]
    private void CloseSelection() => SelectedRow = null;

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private Task Copy() => CopyAsync(_selected!.Newest.Text);

    /// <summary>All of a group, the oldest first, as in EVE's file.</summary>
    [RelayCommand(CanExecute = nameof(HasSelection))]
    private Task CopyWithTime() => CopyAsync(string.Join(Environment.NewLine, _selected is GameLogGroup group ? group.Items.Reverse().Select(item => item.WithTime) : [_selected!.Newest.WithTime]));

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void OnlyCharacter() => Character = Characters.FirstOrDefault(choice => choice.Name == _selected!.Newest.Character) ?? Character;

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void OnlyCategory() => Category = Categories.First(choice => choice.Category == _selected!.Newest.Category);

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void HideSimilar()
    {
        _hidden.Add(_selected!.Newest.Pattern);
        Rebuild();
    }

    private async Task CopyAsync(string text)
    {
        if (await _actions.CopyAsync(text))
        {
            (Message, _messageFor) = (Strings.Copied, SecondsOfMessage);
        }
    }

    private void Change(Func<GameLogSettings, GameLogSettings> change) => _settings.Change(s => change(LookOf(s)) is var look && look == LookOf(s) ? s : s with { GameLog = look });

    /// <summary>Boxes give null for a moment when they get other choices. That is not the player.</summary>
    private void Filter<T>(ref T field, T value, string name)
        where T : class
    {
        if (value is not null && !value.Equals(field))
        {
            field = value;
            OnPropertyChanged(name);
            Rebuild();
        }
    }

    private bool IsWanted(GameLogItem item)
    {
        // Who asks for one category wants it, whatever is usually left out.
        bool category = Category?.Category is { } wanted ? item.Category == wanted
            : (item.Category != GameLogCategory.Combat || ShowCombat) && (item.Category != GameLogCategory.System || !Look.HideRoutine);
        return category && (Character?.Name is not { } name || item.Character == name) && (_hidden.Count == 0 || !_hidden.Contains(item.Pattern)) && HasText(item);
    }

    private bool HasText(GameLogItem item)
    {
        string text = Search.Trim();
        return text.Length == 0 || Has(item.Text) || Has(item.Character) || Has(item.CategoryName);

        bool Has(string where) =>
            CultureInfo.InvariantCulture.CompareInfo.IndexOf(where, text, CompareOptions.IgnoreCase | CompareOptions.IgnoreKanaType | CompareOptions.IgnoreWidth) >= 0;
    }

    /// <summary>Takes over what is different: new lines are at the end, and the oldest may be gone.</summary>
    private void OnLinesChanged()
    {
        var lines = _live.GameLines;
        int gone = lines.IsEmpty ? _events.Count : _events.FindIndex(item => ReferenceEquals(item.Line, lines[0]));
        if (gone < 0 || gone == _events.Count)
        {
            // Nothing is as it was, so there is no place to keep either.
            _events.Clear();
            _events.AddRange(lines.Select(Make));
            Rebuild();
        }
        else
        {
            Update(() =>
            {
                _events.GetRange(0, gone).ForEach(_feed.Remove);
                _events.RemoveRange(0, gone);
                int news = 0;
                foreach (var line in lines[_events.Count..])
                {
                    var item = Make(line);
                    _events.Add(item);
                    if (item.IsShown = IsWanted(item))
                    {
                        _feed.Add(item);
                        news++;
                    }
                }

                if (!Follow || !IsAtNewest)
                {
                    NewCount += news;
                }
            });
        }

        RefreshCharacters();

        GameLogItem Make(Core.ClientLogs.GameLine line) => new(++_lastId, line, Look.EveTime);
    }

    /// <summary>Another filter, or another way to group.</summary>
    private void Rebuild()
    {
        Update(() =>
        {
            foreach (var item in _events)
            {
                item.IsShown = IsWanted(item);
            }

            _feed.Reset(_events.Where(item => item.IsShown), Look);
        });
        OnPropertyChanged(nameof(HasChoices));
        OnPropertyChanged(nameof(HasFilters));
        OnPropertyChanged(nameof(HasHidden));
        ShowNewest();
    }

    /// <summary>Changes the rows and finds the selected one again.</summary>
    private void Update(Action change)
    {
        var (rows, selected) = (Rows, _selected);
        _changing = true;
        try
        {
            change();
            if (rows != Rows)
            {
                OnPropertyChanged(nameof(Rows));
            }
        }
        finally
        {
            _changing = false;
        }

        _selected = selected is null ? null : Rows.Contains(selected) ? selected : RowOf(selected.Newest.Id);
        OnPropertyChanged(nameof(SelectedRow));
        if (_selected != selected)
        {
            TellSelection();
        }

        OnPropertyChanged(nameof(Items));
        OnPropertyChanged(nameof(Count));
        OnPropertyChanged(nameof(Empty));
    }

    /// <summary>The row that shows an event now: its own, or that of its group.</summary>
    private GameLogRow? RowOf(long id) =>
        _events.Find(item => item.Id == id) is not { IsShown: true } item ? null : item.Group is { IsExpanded: false } group ? group : item;

    private void TellSelection()
    {
        OnPropertyChanged(nameof(SelectedRow));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(OnlyCharacterText));
        OnPropertyChanged(nameof(OnlyCategoryText));
        CopyCommand.NotifyCanExecuteChanged();
        CopyWithTimeCommand.NotifyCanExecuteChanged();
        OnlyCharacterCommand.NotifyCanExecuteChanged();
        OnlyCategoryCommand.NotifyCanExecuteChanged();
        HideSimilarCommand.NotifyCanExecuteChanged();
    }

    private void RefreshCharacters()
    {
        string[] names = [.. _events.Select(item => item.Character).Concat(_live.Characters.Select(character => character.Name)).Concat(Character?.Name is { } chosen ? [chosen] : [])
            .Distinct().Order(StringComparer.Create(Strings.Culture, ignoreCase: true))];
        if (!names.SequenceEqual(Characters.Skip(1).Select(choice => choice.Name)))
        {
            Characters = [Characters[0], .. names.Select(name => new LogCharacterChoice(name, name))];
            OnPropertyChanged(nameof(Character));
        }
    }

    private void OnStatusChanged()
    {
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(StatusIcon));
        OnPropertyChanged(nameof(StatusTone));
        OnPropertyChanged(nameof(Empty));
    }

    private void OnTicked()
    {
        if (Message is not null && --_messageFor <= 0)
        {
            Message = null;
        }
    }

    private void OnSettingsChanged(AppSettings before)
    {
        var (was, now) = (LookOf(before), Look);
        bool combat = ShowsCombat(before) != ShowCombat;
        if (was == now && !combat)
        {
            return;
        }

        if (was.EveTime != now.EveTime)
        {
            for (int i = 0; i < _events.Count; i++)
            {
                _events[i] = new GameLogItem(_events[i].Id, _events[i].Line, now.EveTime);
            }
        }

        // The mode is up to the view, and following says nothing about what is in the list.
        if (combat || was with { Detailed = now.Detailed, Follow = now.Follow } != now)
        {
            Rebuild();
        }
        else if (now.Follow && !was.Follow)
        {
            ShowNewest();
        }

        OnPropertyChanged(string.Empty);
    }
}

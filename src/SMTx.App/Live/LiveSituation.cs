using System.Collections.Immutable;
using SMTx.App.Characters;
using SMTx.App.Settings;
using SMTx.App.World;
using SMTx.Core.Kills;
using SMTx.Core.Organisations;
using SMTx.Map;

namespace SMTx.App.Live;

/// <summary>A signed-in character's standings towards others.</summary>
/// <param name="Standings">Null until EVE has answered.</param>
/// <param name="KnowsContacts">Whether they allowed the app to read contacts. Otherwise only their own alliance and corporation are known.</param>
public sealed record CharacterStandings(string Name, Standings? Standings, bool KnowsContacts = true);

/// <summary>
/// Combines the logs and the internet data: the situation now, or at a moment in the last hour that the player is looking back to. It outlives the
/// shell. Use it on the UI thread.
/// </summary>
public sealed class LiveSituation : IDisposable
{
    public static readonly TimeSpan Furthest = TimeSpan.FromHours(1);

    /// <summary>How much time passes each second while the last hour is played back.</summary>
    public static readonly TimeSpan PlayStep = TimeSpan.FromMinutes(1);

    private const int SecondsBetweenChecks = 10;

    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly SettingsService _settings;
    private readonly IDisposable _use;
    private int _untilCheck;

    public LiveSituation(LiveData live, WorldData world, SettingsService settings)
    {
        (_live, _world, _settings) = (live, world, settings);
        _use = world.Use(WorldParts.Kills);
        world.Changed += OnWorldChanged;
        live.MarksChanged += MakeMarks;
        live.Ticked += OnTicked;
        settings.Changed += OnSettingsChanged;
        LookAtKills();
        MakeMarks();
    }

    /// <summary>Raised when the recent kills change, or the moment being shown does.</summary>
    public event Action? KillsChanged;

    public event Action? MarksChanged;

    /// <summary>Raised when the home stations or jump clones on the map change.</summary>
    public event Action? ClonesChanged;

    /// <summary>Raised when the player looks at another moment or stops looking back.</summary>
    public event Action? RewindChanged;

    /// <summary>Raised when a character's standings change, another character becomes active, or the player changes how standings are shown.</summary>
    public event Action? StandingsChanged;

    public KillPicture Kills { get; private set; } = KillPicture.Empty;

    /// <summary>Everything that maps show on top of their systems.</summary>
    public LiveMarks Marks { get; private set; } = LiveMarks.None;

    /// <summary>The moment the player is looking back to. Null for now.</summary>
    public DateTimeOffset? Past { get; private set; }

    /// <summary>Whether the last hour is being played back, faster than real time.</summary>
    public bool IsPlaying { get; private set; }

    public DateTimeOffset Moment => Past ?? _live.Now;

    /// <summary>The character whose standings are used, which is the active one. They may not be signed in.</summary>
    public string? StandingsCharacter { get; private set; }

    /// <summary>The standings of every signed-in character.</summary>
    public ImmutableArray<CharacterStandings> AllStandings { get; private set; } = [];

    /// <summary>Whether there are several characters, so that it matters whose standings are shown.</summary>
    public bool HasSeveral { get; private set; }

    /// <summary>The active character's standings towards others. Null if unknown.</summary>
    public Standings? Standings => StandingsOf(StandingsCharacter)?.Standings;

    /// <summary>Whether the player wants alliance names in the colour of their standing, along with its number.</summary>
    public bool ColoursAlliances => _settings.Current.Look.ColoursAlliances;

    /// <summary>The members of the fleet.</summary>
    public ImmutableArray<FleetMark> Fleet
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                MakeMarks();
            }
        }
    } = [];

    /// <summary>The home stations and jump clones of the player's characters, if the player wants them on the map.</summary>
    public ImmutableArray<CloneLocation> Clones
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                MakeMarks();
                ClonesChanged?.Invoke();
            }
        }
    } = [];

    public CharacterStandings? StandingsOf(string? name) => AllStandings.FirstOrDefault(opinion => opinion.Name == name);

    /// <summary>
    /// The characters whose standing towards somebody differs from the active character's. If the active character's is unknown, everyone whose standing is known.
    /// </summary>
    public IEnumerable<(string Name, double? Standing)> Disagreeing(AllianceId? alliance, CorporationId? corporation)
    {
        var level = Standings is { } own ? Standings.LevelOf(own.Of(alliance, corporation)) : (StandingLevel?)null;
        foreach (var opinion in AllStandings.Where(opinion => opinion.Name != StandingsCharacter && opinion.Standings is not null))
        {
            // If a character's contacts are unknown, a missing standing does not mean neutral.
            double? standing = opinion.Standings!.Of(alliance, corporation);
            if ((standing is not null || opinion.KnowsContacts) && Standings.LevelOf(standing) != level)
            {
                yield return (opinion.Name, standing);
            }
        }
    }

    /// <summary>Updates everything at once, so that one character's standings never appear under another's name.</summary>
    public void Take(string? judge, ImmutableArray<CharacterStandings> opinions, bool hasSeveral)
    {
        if (judge != StandingsCharacter || hasSeveral != HasSeveral || !opinions.SequenceEqual(AllStandings))
        {
            (StandingsCharacter, AllStandings, HasSeveral) = (judge, opinions, hasSeveral);
            StandingsChanged?.Invoke();
        }
    }

    /// <summary>Whether there are kills from zKillboard. Otherwise only EVE's own counts are known.</summary>
    public bool HasKills => World.Kills && _world.HasInternet;

    private WorldSettings World => _settings.Current.World;

    /// <summary>Shows the situation as it was some time ago. Zero or less returns to now.</summary>
    public void LookBack(TimeSpan ago)
    {
        IsPlaying = false;
        GoTo(ago <= TimeSpan.Zero ? null : _live.Now - (ago < Furthest ? ago : Furthest));
    }

    /// <summary>Plays from the moment the player is looking at until now, or the whole hour if they are not looking back.</summary>
    public void Play()
    {
        IsPlaying = true;
        GoTo(Past ?? _live.Now - Furthest);
    }

    public void Pause()
    {
        IsPlaying = false;
        RewindChanged?.Invoke();
    }

    public void Dispose()
    {
        _use.Dispose();
        _world.Changed -= OnWorldChanged;
        _live.MarksChanged -= MakeMarks;
        _live.Ticked -= OnTicked;
        _settings.Changed -= OnSettingsChanged;
    }

    private void GoTo(DateTimeOffset? moment)
    {
        if (moment >= _live.Now)
        {
            (moment, IsPlaying) = (null, false);
        }

        Past = moment;
        _live.LookAt(moment);
        LookAtKills();
        MakeMarks();
        RewindChanged?.Invoke();
    }

    private void OnTicked()
    {
        if (Past is { } past)
        {
            // A moment that is left alone keeps getting older, until nothing is known about it any more.
            var next = IsPlaying ? past + PlayStep : past;
            GoTo(_live.Now - next > Furthest ? _live.Now - Furthest : next);
        }
        else if (--_untilCheck <= 0)
        {
            LookAtKills();
        }
    }

    private void OnWorldChanged(WorldParts parts)
    {
        if (parts.HasFlag(WorldParts.Kills))
        {
            LookAtKills();
        }
    }

    private void OnSettingsChanged(AppSettings before)
    {
        if (before.World != _settings.Current.World)
        {
            LookAtKills();

            // The maps then use different data, even if the list was empty both before and after.
            if (before.World.Kills != World.Kills)
            {
                KillsChanged?.Invoke();
            }
        }

        if (before.Look.ColoursAlliances != ColoursAlliances)
        {
            StandingsChanged?.Invoke();
        }

        if (before.Bookmarks != _settings.Current.Bookmarks)
        {
            MakeMarks();
        }
    }

    private void LookAtKills()
    {
        _untilCheck = SecondsBetweenChecks;
        var kills = KillPicture.Create(_world.Kills, Moment, TimeSpan.FromMinutes(Math.Clamp(World.KillMinutes, WorldSettings.MinMinutes, WorldSettings.MaxMinutes)));
        bool isSame = kills.Kills.SequenceEqual(Kills.Kills) && kills.Camps.SequenceEqual(Kills.Camps) && kills.Gangs.Select(gang => gang.Last).SequenceEqual(Kills.Gangs.Select(gang => gang.Last));
        if (!isSame)
        {
            Kills = kills;
            KillsChanged?.Invoke();
            MakeMarks();
        }
    }

    /// <summary>Keeps every part that has not changed, so that it is not redrawn.</summary>
    private void MakeMarks()
    {
        ImmutableArray<KillMark> kills = [.. Kills.Systems.Select(system => new KillMark(system.Key, system.Value.All)).OrderBy(mark => mark.System.Value)];
        ImmutableArray<CampMark> camps = [.. Kills.Camps.Select(camp => new CampMark(camp.System, camp.Gate))];
        ImmutableArray<GangMark> gangs = [.. Kills.Gangs.Select(gang => new GangMark([.. gang.Path.Select(stop => stop.System)], gang.Pilots))];
        ImmutableArray<BookmarkMark> bookmarks = [.. _settings.All().Select(bookmark => new BookmarkMark(bookmark.Id, bookmark.ColourOf()))];
        ImmutableArray<CloneMark> clones = [.. Clones.Select(clone => new CloneMark(clone.System, clone.IsHome)).Distinct()];
        var marks = _live.Marks with
        {
            Kills = Marks.Kills.SequenceEqual(kills) ? Marks.Kills : kills,
            Camps = Marks.Camps.SequenceEqual(camps) ? Marks.Camps : camps,
            Gangs = Marks.Gangs.Length == gangs.Length && Marks.Gangs.Zip(gangs).All(pair => pair.First.Pilots == pair.Second.Pilots && pair.First.Path.SequenceEqual(pair.Second.Path)) ? Marks.Gangs : gangs,
            Fleet = Past is null ? Fleet : [], // their past locations are unknown
            Bookmarks = Marks.Bookmarks.SequenceEqual(bookmarks) ? Marks.Bookmarks : bookmarks,
            Clones = Marks.Clones.SequenceEqual(clones) ? Marks.Clones : clones,
        };
        if (marks != Marks)
        {
            Marks = marks;
            MarksChanged?.Invoke();
        }
    }
}

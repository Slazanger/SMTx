using System.Globalization;
using System.Resources;
using System.Runtime.CompilerServices;

namespace SMTx.App.Resources;

/// <summary>
/// Every text the player sees, in the chosen language. Each property is an entry with the same name in Strings.resx,
/// which is English, and in a file for each other language of <see cref="AppLanguage"/>.
/// </summary>
public static class Strings
{
    private static readonly ResourceManager Texts = new(typeof(Strings).FullName!, typeof(Strings).Assembly);

    /// <summary>
    /// The language to read. Set once at the start and when the player chooses another. Not the thread's culture, because a
    /// change to that ends with the callback it is made in.
    /// </summary>
    public static CultureInfo Culture { get; set; } = CultureInfo.CurrentUICulture;

    public static string AppName => Get();

    public static string DockClose => Get();

    public static string DockCloseAll => Get();

    public static string DockCloseOthers => Get();

    public static string DockCloseLeft => Get();

    public static string DockCloseRight => Get();

    public static string DockCloseAbove => Get();

    public static string DockCloseBelow => Get();

    public static string DockFloat => Get();

    public static string DockFloatAll => Get();

    public static string DockBack => Get();

    public static string DockAsTab => Get();

    public static string DockFold => Get();

    public static string DockShow => Get();

    public static string DockSplitBeside => Get();

    public static string DockSplitBelow => Get();

    public static string DockTabs => Get();

    public static string DockTabsTop => Get();

    public static string DockTabsLeft => Get();

    public static string DockTabsRight => Get();

    public static string DockArrangement => Get();

    public static string DockWindows => Get();

    public static string Loading => Get();

    public static string LoadFailed => Get();

    public static string SettingsNotRead => Get();

    public static string SettingsNotSaved => Get();

    public static string Dismiss => Get();

    public static string PanelMap => Get();

    public static string PanelRegions => Get();

    public static string PanelDetails => Get();

    public static string PanelPreferences => Get();

    public static string MenuPanels => Get();

    public static string MenuView => Get();

    public static string NewMap => Get();

    public static string ResetLayout => Get();

    public static string FullScreen => Get();

    public static string LargerText => Get();

    public static string SmallerText => Get();

    public static string NormalText => Get();

    public static string Find => Get();

    public static string FindHint => Get();

    public static string FindNothing => Get();

    public static string KindSystem => Get();

    public static string KindConstellation => Get();

    public static string KindRegion => Get();

    public static string KindCommand => Get();

    public static string LayoutSchematic => Get();

    public static string LayoutGeographic => Get();

    public static string LayoutSchematicHint => Get();

    public static string LayoutGeographicHint => Get();

    public static string UseSchematic => Get();

    public static string UseGeographic => Get();

    public static string ZoomIn => Get();

    public static string ZoomOut => Get();

    public static string ShowAll => Get();

    public static string NothingSelected => Get();

    public static string Region => Get();

    public static string Constellation => Get();

    public static string Faction => Get();

    public static string Security => Get();

    public static string SecurityHigh => Get();

    public static string SecurityLow => Get();

    public static string SecurityNull => Get();

    public static string SecurityValue => Get();

    public static string Stations => Get();

    public static string Radius => Get();

    public static string RadiusValue => Get();

    public static string BlueStar => Get();

    public static string IceBelt => Get();

    public static string JoveObservatory => Get();

    public static string JoveGate => Get();

    public static string MarketHub => Get();

    public static string PointOfInterest => Get();

    public static string Invasion => Get();

    public static string InvasionEdencomMinorVictory => Get();

    public static string InvasionEdencomFortress => Get();

    public static string InvasionTriglavianMinorVictory => Get();

    public static string AlsoHere => Get();

    public static string Neighbours => Get();

    public static string CopyName => Get();

    public static string CopyInGameLink => Get();

    public static string CopyInGameLinkHint => Get();

    public static string OpenDotlan => Get();

    public static string OpenZKillboard => Get();

    public static string ShowInUniverse => Get();

    public static string ShowOnMap => Get();

    public static string ShowConstellation => Get();

    public static string ShowRegion => Get();

    public static string NotCopied => Get();

    public static string PageNotOpened => Get();

    public static string RegionsHint => Get();

    public static string Language => Get();

    public static string LanguageSystem => Get();

    public static string TextSize => Get();

    public static string MapSection => Get();

    public static string ShowConstellationBorders => Get();

    public static string TrueSecurity => Get();

    public static string SimpleSecurity => Get();

    public static string MarkersSection => Get();

    public static string MarkerStationsHint => Get();

    public static string MarkerPoints => Get();

    public static string MarkerInvasion => Get();

    public static string MarkerObservatories => Get();

    public static string MarkerBlueStars => Get();

    public static string MarkerIce => Get();

    public static string ColoursSection => Get();

    public static string Scheme => Get();

    public static string SchemeDark => Get();

    public static string SchemeClassic => Get();

    public static string SchemeLight => Get();

    public static string SchemeCopy => Get();

    public static string SchemeCopyName => Get();

    public static string SchemeDelete => Get();

    public static string SchemeName => Get();

    public static string SchemeBuiltIn => Get();

    public static string ColourBackground => Get();

    public static string ColourSystemName => Get();

    public static string ColourConstellationName => Get();

    public static string ColourRegionName => Get();

    public static string ColourExit => Get();

    public static string ColourGate => Get();

    public static string ColourConstellationGate => Get();

    public static string ColourRegionGate => Get();

    public static string ColourConstellationBorder => Get();

    public static string ColourConstellationHighlight => Get();

    public static string ColourCard => Get();

    public static string ColourCardOutline => Get();

    public static string ColourSelection => Get();

    public static string ColourHover => Get();

    public static string ColourHostile => Get();

    public static string ColourClear => Get();

    public static string ColourCharacter => Get();

    public static string ColourDangerZone => Get();

    public static string Follow => Get();

    public static string FollowHint => Get();

    public static string LogsOff => Get();

    public static string LogsLive => Get();

    public static string LogsStale => Get();

    public static string LogsUnavailable => Get();

    public static string ActionSound => Get();

    public static string ActionNotification => Get();

    public static string ActionFlash => Get();

    public static string ActionSpeech => Get();

    public static string ActiveCharacter => Get();

    public static string AddRule => Get();

    public static string RemoveRule => Get();

    public static string ResetRules => Get();

    public static string ResetRulesHint => Get();

    public static string RuleDetails => Get();

    public static string RuleWhen => Get();

    public static string RuleWhere => Get();

    public static string RuleTexts => Get();

    public static string RuleCharacters => Get();

    public static string QuietSeconds => Get();

    public static string TriggerReport => Get();

    public static string TriggerObservatory => Get();

    public static string TriggerGate => Get();

    public static string TriggerDecloaked => Get();

    public static string TriggerUnderAttack => Get();

    public static string AnyDistance => Get();

    public static string AreaJumps => Get();

    public static string AreaDangerZone => Get();

    public static string WithinJumps => Get();

    public static string AlsoUnknown => Get();

    public static string Volume => Get();

    public static string Mute => Get();

    public static string TrySound => Get();

    public static string SoundWoop => Get();

    public static string SoundPing => Get();

    public static string SoundAlarm => Get();

    public static string AlertReport => Get();

    public static string AlertReportCount => Get();

    public static string AlertReportUnknown => Get();

    public static string AlertJumps => Get();

    public static string AlertDecloaked => Get();

    public static string AlertUnderAttack => Get();

    public static string ShowCombat => Get();

    public static string GameLogEmpty => Get();

    public static string ClearList => Get();

    public static string ClearIntelHint => Get();

    public static string HideQuiet => Get();

    public static string NearestFirst => Get();

    public static string IntelQuestion => Get();

    public static string IntelClear => Get();

    public static string IntelHostiles => Get();

    public static string IntelReport => Get();

    public static string IntelNoSystem => Get();

    public static string IntelAllHidden => Get();

    public static string IntelNothingYet => Get();

    public static string JumpsFrom => Get();

    public static string OpenLink => Get();

    public static string Online => Get();

    public static string Offline => Get();

    public static string PlaceUnknown => Get();

    public static string NoCharacters => Get();

    public static string FollowOnMap => Get();

    public static string ClearWarning => Get();

    public static string DangerZoneJumps => Get();

    public static string LiveSection => Get();

    public static string FreshSeconds => Get();

    public static string StaleSeconds => Get();

    public static string HistoricSeconds => Get();

    public static string CharacterNames => Get();

    public static string OfflineCharacters => Get();

    public static string FollowWindow => Get();

    public static string PanelIntel => Get();

    public static string PanelCharacters => Get();

    public static string PanelGameLog => Get();

    public static string PanelAlerts => Get();

    public static string PanelSetup => Get();

    public static string SetupInvitation => Get();

    public static string SetupOpen => Get();

    public static string SetupLater => Get();

    public static string SetupFolder => Get();

    public static string SetupNoFolder => Get();

    public static string SetupNoClient => Get();

    public static string LastWritten => Get();

    public static string ChooseFolder => Get();

    public static string FindFolder => Get();

    public static string FolderWithoutLogs => Get();

    public static string SetupChannels => Get();

    public static string ChannelTexts => Get();

    public static string RecentChannels => Get();

    public static string ChannelIsRead => Get();

    public static string ReadChannel => Get();

    public static string SetupTest => Get();

    public static string TestWaiting => Get();

    public static string TestHeard => Get();

    public static string SetupFilters => Get();

    public static string ClearWords => Get();

    public static string IgnoredTexts => Get();

    public static string OldLogs => Get();

    public static string OldLogsHint => Get();

    public static string OldLogsAge => Get();

    public static string FindOldLogs => Get();

    public static string OldLogsNone => Get();

    public static string OldLogsFound => Get();

    public static string DeleteOldLogs => Get();

    public static string KeepOldLogs => Get();

    public static string OldLogsDeleted => Get();

    public static string OldLogsKept => Get();

    public static string SourceLogs => Get();

    public static string SourceEsi => Get();

    public static string SourceKills => Get();

    public static string SourceInsurgencies => Get();

    public static string SourceStateLive => Get();

    public static string SourceStateStale => Get();

    public static string SourceStateUnavailable => Get();

    public static string SourceStateOff => Get();

    public static string SourceSays => Get();

    public static string SourceLastNews => Get();

    public static string EveTime => Get();

    public static string EveTimeHint => Get();

    public static string ServerPlayers => Get();

    public static string ServerVip => Get();

    public static string ServerUnknown => Get();

    public static string ServerHint => Get();

    /// <summary>Fills in the {0} places of a text.</summary>
    public static string Format(string text, params ReadOnlySpan<object?> values) => string.Format(CultureInfo.CurrentCulture, text, values);

    private static string Get([CallerMemberName] string name = "") =>
        Texts.GetString(name, Culture) ?? throw new MissingManifestResourceException($"Strings.resx has no \"{name}\".");
}

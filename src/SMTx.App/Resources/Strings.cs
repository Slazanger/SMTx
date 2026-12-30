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

    public static string Options => Get();

    public static string OptionsGeneral => Get();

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

    /// <summary>On the tab of a map that shows everything.</summary>
    public static string NewEden => Get();

    /// <summary>In the list of regions.</summary>
    public static string WholeMap => Get();

    public static string OnlyRegionHint => Get();

    /// <summary>In the list of regions: the maps of the two warzones.</summary>
    public static string Frontlines => Get();

    public static string FrontlinesHint => Get();

    public static string WarzoneMinmatar => Get();

    public static string WarzoneCaldari => Get();

    public static string ShowWarzone => Get();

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

    public static string ShowSystemDetails => Get();

    public static string ShowIn => Get();

    public static string Universe => Get();

    public static string Copy => Get();

    public static string SystemName => Get();

    public static string InGameLink => Get();

    public static string OpenExternally => Get();

    public static string Dotlan => Get();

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

    public static string Pinned => Get();

    public static string PinCharacter => Get();

    public static string PinnedHint => Get();

    public static string SwitchHint => Get();

    public static string NoCharacter => Get();

    public static string StandingsOf => Get();
    public static string StandingsUnknown => Get();
    public static string ChooseCharacters => Get();
    public static string ReasonNotAllowed => Get();
    public static string ReasonNotSignedIn => Get();
    public static string ReasonTurnedOff => Get();
    public static string RouteOnlyInApp => Get();
    public static string RouteTo => Get();
    public static string AlertsOffFor => Get();
    public static string CharacterAlerts => Get();
    public static string CharacterAlertsOff => Get();
    public static string JumpRangeFollowsNamed => Get();
    public static string OwnShipFor => Get();
    public static string OwnWayFor => Get();
    public static string OwnWayOnly => Get();
    public static string OwnWayRest => Get();
    public static string SwitchTo => Get();

    public static string Unpin => Get();

    public static string SetDestinationFor => Get();

    public static string AddWaypointFor => Get();

    public static string ClearRouteFor => Get();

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

    public static string ColourKill => Get();

    public static string IskBillions => Get();

    public static string IskMillions => Get();

    public static string DaysHours => Get();

    public static string HoursMinutes => Get();

    public static string Minutes => Get();

    public static string UnknownName => Get();

    public static string UnknownShip => Get();

    public static string Pod => Get();

    public static string VulnerableNow => Get();

    public static string VulnerableLater => Get();

    public static string CampaignHub => Get();

    public static string CampaignClaim => Get();

    public static string CampaignStation => Get();

    public static string CampaignFreeport => Get();

    public static string CampaignOther => Get();

    public static string StartsIn => Get();

    public static string CampaignScore => Get();

    public static string CampaignRunning => Get();

    public static string IncursionEstablished => Get();

    public static string IncursionMobilizing => Get();

    public static string IncursionWithdrawing => Get();

    public static string WarFrontline => Get();

    public static string WarCommand => Get();

    public static string WarRearguard => Get();

    public static string WarVulnerable => Get();

    public static string StandingTerrible => Get();

    public static string StandingBad => Get();

    public static string StandingNeutral => Get();

    public static string StandingGood => Get();

    public static string StandingExcellent => Get();

    public static string Smartbombs => Get();

    public static string Bubbles => Get();

    public static string LensNoInternet => Get();

    public static string LensWaiting => Get();

    public static string LensNeedsSignIn => Get();

    public static string LensNeedsHour => Get();

    public static string ShipsAndPods => Get();

    public static string KillsShort => Get();

    public static string ChangeShort => Get();

    public static string SuppressionShort => Get();

    public static string PanelKills => Get();

    public static string PanelCamps => Get();

    public static string CampsNone => Get();

    public static string CampsAllHidden => Get();

    public static string PanelSovereignty => Get();

    public static string PanelConflicts => Get();

    public static string KillsInRegion => Get();

    public static string KillsEverywhere => Get();

    public static string KillsOff => Get();

    public static string KillsNothingYet => Get();

    public static string KillsAllHidden => Get();

    public static string KilledBy => Get();

    public static string CampAt => Get();

    public static string CampSays => Get();

    public static string GangIn => Get();

    public static string GangSays => Get();

    public static string KillGuesses => Get();

    public static string KillsOn => Get();

    public static string KillsPods => Get();

    public static string KillMinutes => Get();

    public static string NoCampaigns => Get();

    public static string Defender => Get();

    public static string NothingNow => Get();

    public static string Incursions => Get();

    public static string Insurgencies => Get();

    public static string MilitiaSays => Get();

    public static string WarProgress => Get();

    public static string WarContested => Get();

    public static string IncursionInfluence => Get();

    public static string IncursionStaging => Get();

    public static string IncursionBoss => Get();

    public static string InsurgencyCorruption => Get();

    public static string InsurgencySuppression => Get();

    public static string LensName => Get();

    public static string GroundName => Get();

    public static string LensSecurity => Get();

    public static string LensIntel => Get();

    public static string LensRatting => Get();

    public static string LensTravel => Get();

    public static string LensSovereignty => Get();

    public static string LensWar => Get();

    public static string LensInsurgency => Get();

    public static string LensSecurityHint => Get();

    public static string LensIntelHint => Get();

    public static string LensRattingHint => Get();

    public static string LensTravelHint => Get();

    public static string LensSovereigntyHint => Get();

    public static string LensWarHint => Get();

    public static string LensInsurgencyHint => Get();

    public static string GroundNone => Get();

    public static string GroundOwner => Get();

    public static string GroundStandings => Get();

    public static string GroundTimers => Get();

    public static string GroundIncursions => Get();

    public static string GroundNpcChange => Get();

    public static string GroundOccupier => Get();

    public static string GroundNoneHint => Get();

    public static string GroundOwnerHint => Get();

    public static string GroundStandingsHint => Get();

    public static string GroundTimersHint => Get();

    public static string GroundIncursionsHint => Get();

    public static string GroundNpcChangeHint => Get();

    public static string GroundOccupierHint => Get();

    public static string JumpsCount => Get();

    public static string NpcKillsCount => Get();

    public static string PossibleCamp => Get();

    public static string OwnerCapital => Get();

    public static string Defence => Get();

    public static string DefenceLevels => Get();

    public static string Vulnerable => Get();

    public static string Campaign => Get();

    public static string CorruptionAndSuppression => Get();

    public static string PodKill => Get();

    public static string ShipKill => Get();

    public static string FeedKills => Get();

    public static string SignIn => Get();

    public static string CancelSignIn => Get();

    public static string SignInWaiting => Get();

    public static string SignedIn => Get();

    public static string SignInAgain => Get();

    public static string SignInLost => Get();

    public static string SignOut => Get();

    public static string SignInTitle => Get();

    public static string SignInAbout => Get();

    public static string SignInContacts => Get();

    public static string ClientId => Get();

    public static string ClientHint => Get();

    public static string OpenDevelopers => Get();

    public static string SignInPageDone => Get();

    public static string SignInPageFailed => Get();

    public static string SignInDenied => Get();

    public static string SignInFailed => Get();

    public static string SignInNotSaved => Get();

    public static string SignInNotRead => Get();

    public static string SignOutNotForgotten => Get();

    public static string SignOutNotTold => Get();

    public static string NoTokenStore => Get();

    public static string SourceSignIn => Get();

    public static string PanelBookmarks => Get();

    public static string NoBookmarks => Get();

    public static string AddBookmark => Get();

    public static string RemoveBookmark => Get();

    public static string BookmarkColour => Get();

    public static string BookmarkNote => Get();

    public static string BookmarkAlerts => Get();

    public static string BookmarkAlertsOn => Get();

    public static string ColourYellow => Get();

    public static string ColourGreen => Get();

    public static string ColourBlue => Get();

    public static string ColourRed => Get();

    public static string ColourPurple => Get();

    public static string ColourWhite => Get();

    public static string TriggerKill => Get();

    public static string AreaBookmarks => Get();

    public static string AlertKill => Get();

    public static string AlertKillText => Get();

    public static string Rewind => Get();

    public static string RewindHint => Get();

    public static string RewindPlay => Get();

    public static string RewindPause => Get();

    public static string RewindShows => Get();

    public static string RewindNow => Get();

    public static string RewindClose => Get();

    public static string ShowLens => Get();

    public static string SignInNeedsClient => Get();

    public static string OwnersOf => Get();

    public static string SystemCount => Get();

    public static string FightsInRegion => Get();

    public static string FightsElsewhere => Get();

    public static string LensKillsMissing => Get();

    public static string PanelRoute => Get();

    public static string PanelConnections => Get();

    public static string PanelJumps => Get();

    public static string SetDestination => Get();

    public static string AddWaypoint => Get();

    public static string SetDestinationAll => Get();

    public static string AddWaypointAll => Get();

    public static string ClearRoute => Get();

    public static string ClearRouteAll => Get();

    public static string StartRoute => Get();

    public static string AvoidNamed => Get();

    public static string AvoidNoLonger => Get();

    public static string RouteAvoided => Get();

    public static string MoveUp => Get();

    public static string MoveDown => Get();

    public static string Remove => Get();

    public static string Waypoint => Get();

    public static string OffTheMap => Get();

    public static string ShowOnTheMap => Get();

    public static string AddStopNamed => Get();

    public static string AddStopNothing => Get();

    public static string RouteEmpty => Get();

    public static string RouteNoStart => Get();

    public static string RouteFrom => Get();

    public static string RouteFromCharacter => Get();

    public static string RouteStartAtCharacter => Get();

    public static string RouteNoWay => Get();

    public static string RouteSaferWay => Get();

    public static string RouteShorterWay => Get();

    public static string RouteTakeSafer => Get();

    public static string RouteTakeShorter => Get();

    public static string RouteOptions => Get();

    public static string RouteShortest => Get();

    public static string RouteSafest => Get();

    public static string RoutePreferLow => Get();

    public static string RouteAroundDanger => Get();

    public static string RouteBridges => Get();

    public static string RouteThera => Get();

    public static string RouteTurnur => Get();

    public static string RouteZarzakh => Get();

    public static string RouteInGame => Get();

    public static string RouteInGameHint => Get();

    public static string RouteEverySystem => Get();

    public static string RouteAnimate => Get();

    public static string RouteCopy => Get();

    public static string RouteSetNow => Get();

    public static string RouteSetInGame => Get();

    public static string RouteNotSetInGame => Get();

    public static string ByBridge => Get();

    public static string ByWormhole => Get();

    public static string DangerCamp => Get();

    public static string DangerCampNearby => Get();

    public static string DangerGang => Get();

    public static string DangerHostiles => Get();

    public static string DangerKills => Get();

    public static string SourceWormholes => Get();

    public static string HolesTitle => Get();

    public static string HolesHint => Get();

    public static string HolesFailed => Get();

    public static string HolesNotYet => Get();

    public static string HolesNone => Get();

    public static string HoleShip => Get();

    public static string HoleSmall => Get();

    public static string HoleMedium => Get();

    public static string HoleLarge => Get();

    public static string HoleExtraLarge => Get();

    public static string HoleCapital => Get();

    public static string HoleUnknown => Get();

    public static string HoleSignatures => Get();

    public static string HoleLeft => Get();

    public static string BridgesTitle => Get();

    public static string BridgesAnimate => Get();

    public static string BridgesSearch => Get();

    public static string BridgesSearchHint => Get();

    public static string BridgesPaste => Get();

    public static string BridgesImport => Get();

    public static string BridgesExport => Get();

    public static string BridgesFound => Get();

    public static string BridgesUnread => Get();

    public static string BridgeSummary => Get();

    public static string BridgeIncomplete => Get();

    public static string BridgeUse => Get();

    public static string SignInWaypoints => Get();

    public static string SignInStructures => Get();

    public static string SignInScopesHint => Get();

    public static string ShipSupercapital => Get();

    public static string ShipCapital => Get();

    public static string ShipCommandCarrier => Get();

    public static string ShipLancer => Get();

    public static string ShipBlackOps => Get();

    public static string ShipIndustrial => Get();

    public static string JumpShip => Get();

    public static string JumpSkill => Get();

    public static string JumpRangeIs => Get();

    public static string LightYears => Get();

    public static string JumpRangeTitle => Get();

    public static string JumpRangeFollows => Get();

    public static string JumpShowFrom => Get();

    public static string JumpHideFrom => Get();

    public static string JumpShowFromNamed => Get();

    public static string JumpShowFromNothing => Get();

    public static string JumpReach => Get();

    public static string JumpPlanTitle => Get();

    public static string JumpPlanEmpty => Get();

    public static string JumpFrom => Get();

    public static string JumpTo => Get();

    public static string JumpFindSystem => Get();

    public static string JumpUseSelected => Get();

    public static string JumpUsePlace => Get();

    public static string JumpSwap => Get();

    public static string JumpFromHere => Get();

    public static string JumpToHere => Get();

    public static string JumpThroughHere => Get();

    public static string JumpRelease => Get();

    public static string JumpReleaseAll => Get();

    public static string JumpInsteadHint => Get();

    public static string JumpTiredNow => Get();

    public static string JumpStart => Get();

    public static string JumpSummary => Get();

    public static string JumpDestination => Get();

    public static string JumpManual => Get();

    public static string JumpTileJumps => Get();

    public static string JumpTileStops => Get();

    public static string JumpTileDistance => Get();

    public static string JumpTileWaiting => Get();

    public static string JumpWaitLabel => Get();

    public static string JumpFatigueLabel => Get();

    public static string TimeHoursMinutes => Get();

    public static string TimeMinutes => Get();

    public static string JumpChangeStop => Get();

    public static string JumpChangeStopNamed => Get();

    public static string JumpCurrent => Get();

    public static string JumpAlternatives => Get();

    public static string JumpAlternativesHint => Get();

    public static string JumpCloseEditor => Get();

    public static string JumpAgain => Get();

    public static string JumpOptions => Get();

    public static string JumpLevel => Get();

    public static string JumpAvoidNone => Get();

    public static string JumpWaypoints => Get();

    public static string JumpRemoveWaypoint => Get();

    public static string Copied => Get();

    public static string JumpHint => Get();

    public static string BeaconsTitle => Get();

    public static string BeaconsHint => Get();

    public static string BeaconsUnknown => Get();

    public static string ColourRoute => Get();

    public static string ColourBridge => Get();

    public static string ColourWormhole => Get();

    public static string ColourReach => Get();

    public static string RouteOnlyPlanned => Get();

    public static string RoutePartlySetInGame => Get();

    public static string RouteClearedInGame => Get();

    public static string JumpHideAll => Get();

    public static string ShipAnsiblex => Get();

    public static string BridgeOff => Get();

    public static string BridgeRefused => Get();

    public static string BridgeOnlyFrom => Get();

    public static string BridgeNotKnown => Get();

    public static string BridgesRule => Get();

    public static string RouteBridgesRefused => Get();

    public static string HoleHere => Get();

    public static string BridgesClear => Get();

    public static string BridgesClearSure => Get();

    public static string PanelOverlay => Get();

    public static string OverlayAbout => Get();

    public static string OverlayOfActive => Get();

    public static string OverlayOpen => Get();

    public static string OverlayClose => Get();

    public static string OverlayToggle => Get();

    public static string OverlayThrough => Get();

    public static string OverlayThroughHint => Get();

    public static string OverlayKeys => Get();

    public static string OverlayKeysTaken => Get();

    public static string OverlayNoKeys => Get();

    public static string OverlayCannotThrough => Get();

    public static string OverlayWayland => Get();

    public static string OverlayBackByKeys => Get();

    public static string OverlayBackByPanel => Get();

    public static string OverlayRefused => Get();

    public static string OverlayHunter => Get();

    public static string OverlayGatherer => Get();

    public static string OverlayModeHint => Get();

    public static string OverlayNobody => Get();

    public static string OverlayWaits => Get();

    public static string OverlayNoPlace => Get();

    public static string OverlayDangerAhead => Get();

    public static string OverlayNoDanger => Get();

    public static string OverlayLook => Get();

    public static string OverlayGround => Get();

    public static string OverlayStrength => Get();

    public static string OverlayJumps => Get();

    public static string OverlayStrip => Get();

    public static string OverlayHunterLook => Get();

    public static string OverlayWholeRegion => Get();

    public static string OverlayNpcKills => Get();

    public static string OverlayNpcChange => Get();

    public static string WindowSection => Get();

    public static string WindowOnTop => Get();

    public static string WindowOnTopWayland => Get();

    public static string MinimiseToTray => Get();

    public static string CloseToTray => Get();

    public static string TrayHint => Get();

    public static string NoTray => Get();

    public static string TrayOpen => Get();

    public static string Quit => Get();

    public static string FileNotRead => Get();

    public static string FileNotSaved => Get();

    public static string PanelSignatures => Get();

    public static string PanelLocal => Get();

    public static string PasteClipboard => Get();

    public static string PasteEmpty => Get();

    public static string PasteUnknown => Get();

    public static string PasteOnlyAnomalies => Get();

    public static string PasteNoSystem => Get();

    public static string NoSystem => Get();

    public static string TimeAgo => Get();

    public static string SignatureUnknown => Get();

    public static string SignatureGone => Get();

    public static string SignaturesPasted => Get();

    public static string SignaturesRemoveGone => Get();

    public static string SignaturesCopy => Get();

    public static string SignaturesClearSure => Get();

    public static string SignaturesHint => Get();

    public static string SignaturesElsewhere => Get();

    public static string SignaturesGoThere => Get();

    public static string SignaturesOthers => Get();

    public static string SignaturesCount => Get();

    public static string LocalHint => Get();

    public static string ScanTitle => Get();

    public static string ScanNear => Get();

    public static string ScanOthers => Get();

    public static string PilotsTitle => Get();

    public static string PilotsSearching => Get();

    public static string PilotsUnknown => Get();

    public static string PilotsProblem => Get();

    public static string PilotsPause => Get();

    public static string PilotsLookUp => Get();

    public static string PilotsLookUpSome => Get();

    public static string PilotsLooking => Get();

    public static string PilotsStop => Get();

    public static string PilotsShowAll => Get();

    public static string PilotsOrder => Get();

    public static string PilotsShowFriends => Get();

    public static string PilotsHidden => Get();

    public static string OrderThreat => Get();

    public static string OrderName => Get();

    public static string OrderCorporation => Get();

    public static string OrderAlliance => Get();

    public static string ThreatHigh => Get();

    public static string ThreatMedium => Get();

    public static string ThreatLow => Get();

    public static string PilotNoFights => Get();

    public static string PilotNotAsked => Get();

    public static string PilotFights => Get();

    public static string StyleFleet => Get();

    public static string StyleAlone => Get();

    public static string StyleMixed => Get();

    public static string StyleUnknown => Get();

    public static string PilotShips => Get();

    public static string PilotMayCommand => Get();

    public static string PilotMonitor => Get();

    public static string PilotMayCyno => Get();

    public static string PilotCyno => Get();

    public static string PilotBusy => Get();

    public static string PilotBusyNow => Get();

    public static string PilotHour => Get();

    public static string PilotNotes => Get();

    public static string PilotCommander => Get();

    public static string PilotCamper => Get();

    public static string PilotHunter => Get();

    public static string PilotGanker => Get();

    public static string OpenEveWho => Get();

    public static string Storms => Get();

    public static string Storm => Get();

    public static string SourceStorms => Get();

    public static string GroundStormsHint => Get();

    public static string StormElectric => Get();

    public static string StormExotic => Get();

    public static string StormGamma => Get();

    public static string StormPlasma => Get();

    public static string StormCenter => Get();

    public static string StormStrong => Get();

    public static string StormWeak => Get();

    public static string StormSince => Get();

    public static string LensUpgrades => Get();

    public static string LensUpgradesHint => Get();

    public static string LensNoUpgrades => Get();

    public static string PanelHubs => Get();

    public static string HubsHint => Get();

    public static string HubsExample => Get();

    public static string HubsSave => Get();

    public static string HubsClearSure => Get();

    public static string HubsPasted => Get();

    public static string HubsNotRead => Get();

    public static string HubsNoSystem => Get();

    public static string UpgradeOnline => Get();

    public static string UpgradeOffline => Get();

    public static string PanelFleet => Get();

    public static string ColourFleet => Get();

    public static string SignInFleet => Get();

    public static string FleetHere => Get();

    public static string FleetCount => Get();

    public static string FleetNeedsSignIn => Get();

    public static string FleetWaiting => Get();

    public static string FleetNone => Get();

    public static string FleetNotBoss => Get();

    public static string FleetOnMap => Get();

    public static string FleetShips => Get();

    public static string FleetNames => Get();

    public static string OwnLenses => Get();

    public static string OwnLensHint => Get();

    public static string OwnLensName => Get();

    public static string OwnLensSave => Get();

    public static string ShowGround => Get();

    public static string Cancel => Get();

    public static string FileTooBig => Get();

    public static string SharedOtherFile => Get();

    public static string SharedNewer => Get();

    public static string PanelSharing => Get();

    public static string SharingGive => Get();

    public static string SharingHint => Get();

    public static string SharingRules => Get();

    public static string SharingChannels => Get();

    public static string SharingBookmarks => Get();

    public static string SharingSave => Get();

    public static string SharingSaved => Get();

    public static string SharingNotSaved => Get();

    public static string SharingNotRead => Get();

    public static string SharingGet => Get();

    public static string SharingOpen => Get();

    public static string SharingFound => Get();

    public static string SharingCount => Get();

    public static string SharingNothing => Get();

    public static string SharingTaken => Get();

    public static string SmtTitle => Get();

    public static string SmtHint => Get();

    public static string SmtLookAt => Get();

    public static string SmtChoose => Get();

    public static string SmtUnknown => Get();

    public static string SmtLook => Get();

    public static string SmtLookDetail => Get();

    public static string SmtAlertsDetail => Get();

    public static string SmtOverlayDetail => Get();

    public static string SmtColoursDetail => Get();

    public static string SmtBridges => Get();

    public static string SmtBeacons => Get();

    public static string CampaignNodes => Get();

    public static string Legend => Get();

    public static string OnlyOwner => Get();

    public static string AllOwners => Get();

    public static string PickOwner => Get();

    public static string FileHeld => Get();

    public static string SmtZones => Get();

    public static string OtherCopySilent => Get();

    public static string OtherTab => Get();

    public static string InsurgenciesNotInBrowser => Get();

    public static string PanelAbout => Get();

    public static string AboutIntroduction => Get();

    public static string AboutReport => Get();

    public static string AboutCopyDetails => Get();

    public static string AboutCopied => Get();

    public static string AboutReportHint => Get();

    public static string AboutHome => Get();

    public static string AboutDiscordServer => Get();

    public static string AboutLicences => Get();

    public static string UpdateSection => Get();

    public static string UpdateUnknown => Get();

    public static string UpdateChecking => Get();

    public static string UpdateNewest => Get();

    public static string UpdateAvailable => Get();

    public static string UpdateDownloading => Get();

    public static string UpdateReady => Get();

    public static string UpdateWaiting => Get();

    public static string UpdateFailed => Get();

    public static string UpdateNotHere => Get();

    public static string UpdateCheck => Get();

    public static string UpdatePage => Get();

    public static string UpdateBySelf => Get();

    public static string UpdateTests => Get();

    public static string UpdateDownload => Get();

    public static string UpdateCancel => Get();

    public static string UpdateNow => Get();

    public static string UpdateAtEnd => Get();

    public static string UpdateNews => Get();

    public static string UpdateLater => Get();

    public static string UpdateSkip => Get();

    public static string PanelAppLog => Get();

    public static string AppLogAbout => Get();

    public static string AppLogOnlyProblems => Get();

    public static string AppLogEmpty => Get();

    public static string AppLogCopy => Get();

    public static string AppLogOpenFolder => Get();

    public static string AppLogNotKept => Get();

    public static string AppLogWarning => Get();

    public static string AppLogError => Get();

    public static string ManageCharacters => Get();

    public static string CharacterPlace => Get();

    public static string CharacterDestination => Get();

    public static string CharacterSignIn => Get();

    public static string NotSignedIn => Get();

    public static string PermissionsTitle => Get();

    public static string PermissionPlace => Get();

    public static string PermissionContacts => Get();

    public static string PermissionGiven => Get();

    public static string PermissionMissing => Get();

    public static string ChangePermissions => Get();

    public static string CharacterOverlay => Get();

    public static string SameAsAll => Get();

    public static string ShipAndSkill => Get();

    public static string Workspace => Get();

    public static string WorkspaceHint => Get();

    public static string WorkspaceExplore => Get();

    public static string WorkspaceHunt => Get();

    public static string WorkspaceTravel => Get();

    public static string WorkspaceCustom => Get();

    public static string WorkspaceExploreHint => Get();

    public static string WorkspaceHuntHint => Get();

    public static string WorkspaceIntelHint => Get();

    public static string WorkspaceTravelHint => Get();

    public static string WorkspaceCustomHint => Get();

    public static string Workspaces => Get();

    public static string WorkspaceOwnHint => Get();

    public static string WorkspaceNew => Get();

    public static string WorkspaceNewName => Get();

    public static string WorkspaceTake => Get();

    public static string WorkspaceReset => Get();

    public static string WorkspaceChanged => Get();

    public static string WorkspaceArrange => Get();

    public static string WorkspaceLayers => Get();

    public static string WorkspaceRange => Get();

    public static string IntelModeCompact => Get();

    public static string IntelModeFeed => Get();

    public static string IntelModeGrouped => Get();

    public static string EventKindName => Get();

    public static string AnyKind => Get();

    public static string TimeRangeName => Get();

    public static string AnyTime => Get();

    public static string LastMinutes => Get();

    public static string JumpsShort => Get();

    public static string MoreFilters => Get();

    public static string EventCount => Get();

    public static string PossibleGang => Get();

    public static string TabOverview => Get();

    public static string TabOwnership => Get();

    public static string TabTimers => Get();

    public static string AllianceCount => Get();

    public static string UpcomingTimers => Get();

    public static string ShowAllCount => Get();

    public static string OwnersNoRegion => Get();

    public static string SystemsUnclaimed => Get();

    public static string SortName => Get();

    public static string SortSoonest => Get();

    public static string SortLatest => Get();

    public static string SortRegion => Get();

    public static string SortDefender => Get();

    public static string SortStructure => Get();

    public static string AnyRegion => Get();

    public static string StructureName => Get();

    public static string AnyStructure => Get();

    public static string DefenderName => Get();

    public static string AnyDefender => Get();

    public static string WithinHours => Get();

    public static string TimersAllHidden => Get();

    public static string ClearFilters => Get();

    public static string HighlightOwner => Get();

    public static string SortMostSystems => Get();

    public static string SortFewestSystems => Get();

    public static string SortOwnerName => Get();

    public static string SortStandings => Get();

    public static string AnyStanding => Get();

    public static string OwnersAllHidden => Get();

    public static string ColumnSystems => Get();

    public static string ColumnShare => Get();

    public static string SystemsHeld => Get();

    public static string TabNavigation => Get();

    public static string TabActivity => Get();

    public static string TabDetails => Get();

    public static string MoreActions => Get();

    public static string ShipLosses => Get();

    public static string PodLosses => Get();

    public static string CountedAt => Get();

    public static string SystemInformation => Get();

    public static string GoingOn => Get();

    public static string ExternalLinks => Get();

    public static string OwnerNotKnown => Get();

    public static string FactionNone => Get();

    public static string SystemNumber => Get();

    public static string EnglishName => Get();

    public static string CopyValue => Get();

    public static string ForCharacter => Get();

    public static string AdvancedNavigation => Get();

    public static string AvoidHint => Get();

    public static string SeveralCharacters => Get();

    public static string CurrentRoute => Get();

    public static string CurrentSystem => Get();

    public static string RouteStatus => Get();

    public static string NoRoute => Get();

    public static string OpenPanelNamed => Get();

    public static string RelatedIntel => Get();

    public static string NoReports => Get();

    public static string ConflictView => Get();

    public static string TabIncursions => Get();

    public static string TabInsurgencies => Get();

    public static string TabStorms => Get();

    public static string NearbyConflicts => Get();

    public static string NearbyAll => Get();

    public static string NearbyRegion => Get();

    public static string NearbyNoPlace => Get();

    public static string NearbyNone => Get();

    public static string SortLongestThere => Get();

    public static string SortNewestThere => Get();

    public static string SortSystem => Get();

    public static string SortKind => Get();

    public static string SortMostContested => Get();

    public static string SortLeastContested => Get();

    public static string SortFaction => Get();

    public static string AnyFaction => Get();

    public static string ColumnSystem => Get();

    public static string ColumnKind => Get();

    public static string ColumnThereFor => Get();

    public static string ThereForHint => Get();

    public static string ColumnContested => Get();

    public static string Influence => Get();

    public static string Suppression => Get();

    public static string NeededSystems => Get();

    public static string StagingIn => Get();

    public static string BossPresent => Get();

    public static string StormNameElectric => Get();

    public static string StormNameExotic => Get();

    public static string StormNameGamma => Get();

    public static string StormNamePlasma => Get();

    public static string WarTaken => Get();

    public static string ConflictsAllHidden => Get();

    public static string NothingContested => Get();

    public static string HighlightOnMap => Get();

    public static string RegionsHintSelect => Get();

    public static string RegionsClickOpens => Get();

    public static string RegionOverlay => Get();

    public static string HighlightConnections => Get();

    public static string FocusMode => Get();

    public static string FocusModeHint => Get();

    public static string FocusReach => Get();

    public static string ConnectionCount => Get();

    public static string FitMap => Get();

    public static string FindRegion => Get();

    public static string RegionDetails => Get();

    public static string OpenRegionMap => Get();

    public static string ShowOnlyRegion => Get();

    public static string ClearSelection => Get();

    public static string SelectRegionHint => Get();

    public static string PlayerKills => Get();

    public static string LargestOwner => Get();

    public static string ConnectedRegions => Get();

    public static string GateCount => Get();

    public static string TabRoutes => Get();

    public static string NearestSystem => Get();

    public static string RouteInRegion => Get();

    public static string SystemsReported => Get();

    public static string RegionNoReports => Get();

    public static string SystemsBySecurity => Get();

    public static string FindCharacter => Get();

    public static string FilterCharacters => Get();

    public static string AllCharacters => Get();

    public static string OtherCharacters => Get();

    public static string NeedsAttention => Get();

    public static string NoCharacterFits => Get();

    public static string ClientRunning => Get();

    public static string ClientClosed => Get();

    public static string ClientUnknown => Get();

    public static string EveClient => Get();

    public static string SignInNoAnswer => Get();

    public static string CharacterWarned => Get();

    public static string TabMapAlerts => Get();

    public static string TabPermissions => Get();

    public static string CharacterInformation => Get();

    public static string CharacterNumber => Get();

    public static string LastUpdate => Get();

    public static string Tracking => Get();

    public static string TrackingFollowed => Get();

    public static string TrackingActive => Get();

    public static string TrackingNone => Get();

    public static string MapTracking => Get();

    public static string QuickSettings => Get();

    public static string DangerRadius => Get();

    public static string UseSharedWay => Get();

    public static string UseSharedShip => Get();

    public static string InUseNow => Get();

    public static string OwnValue => Get();

    public static string SwitchedOn => Get();

    public static string SwitchedOff => Get();

    public static string PermissionExpired => Get();

    public static string PermissionUnknown => Get();

    public static string PermissionsNone => Get();

    public static string PermissionsCount => Get();

    public static string ScopePlace => Get();

    public static string ScopeContacts => Get();

    public static string ScopeWaypoints => Get();

    public static string ShowPlace => Get();

    public static string ManagePermissions => Get();

    public static string Account => Get();

    public static string SignOutHint => Get();

    public static string EventCountOf => Get();

    public static string NewEvents => Get();

    public static string LogSystem => Get();

    public static string LogMarket => Get();

    public static string LogCombat => Get();

    public static string LogNavigation => Get();

    public static string LogWarning => Get();

    public static string LogOther => Get();

    public static string LogDetailed => Get();

    public static string LogKind => Get();

    public static string LogRepeats => Get();

    public static string SearchEvents => Get();

    public static string GameLogAllHidden => Get();

    public static string GroupRepeated => Get();

    public static string GroupSeconds => Get();

    public static string GroupAll => Get();

    public static string HideRoutine => Get();

    public static string HideRoutineHint => Get();

    public static string FollowNewest => Get();

    public static string FollowNewestHint => Get();

    public static string TimesShown => Get();

    public static string TimeLocal => Get();

    public static string TimeEve => Get();

    public static string ClearLog => Get();

    public static string ClearLogHint => Get();

    public static string CopyMessage => Get();

    public static string CopyWithTime => Get();

    public static string OnlyNamed => Get();

    public static string HideSimilar => Get();

    public static string HideSimilarHint => Get();

    public static string ShowHidden => Get();

    public static string OwnersInView => Get();

    public static string WorkspaceStrategic => Get();

    public static string WorkspaceStrategicHint => Get();

    public static string WorkspaceManage => Get();

    public static string WorkspaceSaveIn => Get();

    public static string WorkspaceSaveAs => Get();

    public static string WorkspaceRename => Get();

    public static string WorkspaceEdit => Get();

    public static string WorkspaceNameHint => Get();

    public static string SourceLogsShort => Get();

    public static string SourceEsiShort => Get();

    public static string SourceWormholesShort => Get();

    public static string SourceInsurgenciesShort => Get();

    public static string SourceCharactersShort => Get();

    public static string SourceCharactersStale => Get();

    public static string SourceStateUpdating => Get();

    public static string SourcesTitle => Get();

    public static string SourcesFine => Get();

    public static string SourcesTrouble => Get();

    public static string CharacterMenu => Get();

    public static string MoreMapTools => Get();

    public static string MapPreferences => Get();

    public static string LayerSettings => Get();

    public static string ThemeGraphite => Get();

    public static string ThemeMidnight => Get();

    public static string ThemeAsh => Get();

    public static string ThemeCarbon => Get();

    public static string ThemeSlate => Get();

    public static string ThemeLightGrey => Get();

    public static string AppearanceSection => Get();

    public static string AppearanceTheme => Get();

    public static string AppearancePreview => Get();

    public static string AppearanceMapHint => Get();

    public static string NodeBrightness => Get();

    public static string ConnectionBrightness => Get();

    public static string BrightnessHint => Get();

    public static string DensitySection => Get();

    public static string DensityCompact => Get();

    public static string DensityCompactHint => Get();

    public static string DensityComfortable => Get();

    public static string DensityComfortableHint => Get();

    public static string DensityTouch => Get();

    public static string DensityTouchHint => Get();

    public static string CompanionMore => Get();

    public static string CompanionBack => Get();

    public static string CompanionClose => Get();

    public static string CompanionLarger => Get();

    public static string CompanionSmaller => Get();

    public static string AccessibilitySection => Get();

    public static string ReduceMotion => Get();

    public static string StrongFocus => Get();

    public static string SchemeFollows => Get();

    public static string TabClones => Get();

    public static string HomeStation => Get();

    public static string ImplantsNow => Get();

    public static string ImplantsNone => Get();

    public static string ImplantSlot => Get();

    public static string JumpClones => Get();

    public static string JumpClonesNone => Get();

    public static string LastCloneJump => Get();

    public static string StructureUnnamed => Get();

    public static string ScopeClones => Get();

    public static string SignInClones => Get();

    public static string ClonesNeedSignIn => Get();

    public static string ClonesWaiting => Get();

    public static string HomesOnMap => Get();

    public static string ClonesOnMap => Get();

    public static string ClonesOnMapHint => Get();

    /// <summary>Fills in the {0} places of a text.</summary>
    public static string Format(string text, params ReadOnlySpan<object?> values) => string.Format(CultureInfo.CurrentCulture, text, values);

    private static string Get([CallerMemberName] string name = "") =>
        Texts.GetString(name, Culture) ?? throw new MissingManifestResourceException($"Strings.resx has no \"{name}\".");
}

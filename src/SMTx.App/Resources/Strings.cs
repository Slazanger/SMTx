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

    /// <summary>Fills in the {0} places of a text.</summary>
    public static string Format(string text, params ReadOnlySpan<object?> values) => string.Format(CultureInfo.CurrentCulture, text, values);

    private static string Get([CallerMemberName] string name = "") =>
        Texts.GetString(name, Culture) ?? throw new MissingManifestResourceException($"Strings.resx has no \"{name}\".");
}

using System.Collections.Frozen;

namespace SMTx.Core.Intel;

/// <summary>Words with a fixed meaning in intel channels. Everything the player may want to change is in <see cref="IntelFilters"/> instead.</summary>
internal static class IntelWords
{
    public static readonly FrozenSet<string> Gate = Set(
        "gate", "gates", "stargate", "gt", "sternentor", "sprungtor", "portal", "portail", "гейт", "гейте", "врата", "ゲート", "スターゲート", "게이트", "스타게이트", "星门");

    public static readonly FrozenSet<string> NoVisual = Set("nv", "novis", "novisual", "нв");

    /// <summary>Pairs of words that mean "no visual".</summary>
    public static readonly FrozenSet<string> NoVisualPairs = Set("no visual", "no vis", "no eyes", "not visual");

    public static readonly FrozenSet<string> Request = Set("status", "stat", "stats", "статус");

    /// <summary>Words that, after a number, show that it counts hostiles.</summary>
    public static readonly FrozenSet<string> Hostiles = Set(
        "neut", "neuts", "neutral", "neutrals", "red", "reds", "hostile", "hostiles", "enemy", "enemies", "bad", "bads", "baddies", "man", "men", "people", "guys", "dudes", "pilots", "ships");

    /// <summary>Words that are also the start of a null-sec name.</summary>
    public static readonly FrozenSet<string> NotShortForms = Set(
        "aid", "arg", "beg", "cis", "cut", "dai", "ein", "fat", "fyi", "ion", "ire", "msg", "orb", "sai", "son", "tal", "the", "vol", "yap", "yaw", "all-in", "pre-", "non-", "x-ray", "re-ship");

    /// <summary>A phrase containing one of these is not a pilot's name, unless it starts with a capital.</summary>
    public static readonly FrozenSet<string> Common = Set(
        "i", "a", "an", "the", "is", "are", "was", "in", "on", "at", "to", "of", "and", "or", "they", "they're", "he", "he's", "she", "it", "its", "it's", "you", "we", "me", "my", "his", "their",
        "this", "that", "there", "here", "who", "what", "where", "from", "for", "with", "not", "now", "just", "still", "went", "going", "gone", "coming", "back", "yes", "ok", "hey", "hi", "think");

    public static readonly FrozenSet<string> Not = Set("not", "isnt", "isn't", "aint", "ain't", "never", "не");

    /// <summary>Words that introduce something new about another system: "Jita clear but 3 in Perimeter".</summary>
    public static readonly FrozenSet<string> But = Set("but", "however", "но");

    private static FrozenSet<string> Set(params string[] words) => words.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
}

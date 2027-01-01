using System.Globalization;
using SMTx.App.Resources;

namespace SMTx.App;

/// <summary>What view models do with the lists that they show.</summary>
internal static class Lists
{
    /// <summary>The order of names in the language of the app.</summary>
    public static Comparer<string> ByText { get; } = Comparer<string>.Create((one, other) => string.Compare(one, other, Strings.Culture, CompareOptions.IgnoreCase));

    /// <summary>The old list if it says the same, so that nobody draws it again.</summary>
    public static IReadOnlyList<T> Keep<T>(IReadOnlyList<T> before, IReadOnlyList<T> now) => before.SequenceEqual(now) ? before : now;
}

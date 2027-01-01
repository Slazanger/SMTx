using System.Globalization;
using SMTx.App.Resources;

namespace SMTx.App;

/// <summary>Helpers for the lists that view models show.</summary>
internal static class Lists
{
    /// <summary>Sorts names by the rules of the app's language.</summary>
    public static Comparer<string> ByText { get; } = Comparer<string>.Create((one, other) => string.Compare(one, other, Strings.Culture, CompareOptions.IgnoreCase));

    /// <summary>Returns the old list if its contents are the same, so that it is not redrawn.</summary>
    public static IReadOnlyList<T> Keep<T>(IReadOnlyList<T> before, IReadOnlyList<T> now) => before.SequenceEqual(now) ? before : now;
}

using System.Runtime.CompilerServices;
using CommunityToolkit.Mvvm.ComponentModel;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Core.Universe;

namespace SMTx.App.Details;

/// <param name="Copy">The text copied by the button beside it. Null for no button.</param>
public sealed record Fact(string Label, string Value, string? Copy = null)
{
    /// <summary>The standing towards an alliance named in the value. Null if there is none.</summary>
    public NameMark? Mark { get; init; }

    /// <summary>The label of the copy button.</summary>
    public string CopyText => $"{Strings.CopyValue}: {Label}";
}

/// <summary>The panel's data on one subject. The panel's tabs show what they need from each part, and the panel says when to refresh.</summary>
public abstract class DetailsPart(MapWorkspace maps, Navigation navigation) : ObservableObject
{
    // The last result of each list. If the contents are unchanged, the same object is returned, so that it is not redrawn.
    private readonly Dictionary<string, object> _lists = [];

    protected MapWorkspace Maps { get; } = maps;

    protected Navigation Navigation { get; } = navigation;

    /// <summary>The system shown in the panel.</summary>
    protected SolarSystem? System => Navigation.Selected is { } id ? Maps.Data.Find(id) : null;

    /// <summary>Called when the underlying data has changed.</summary>
    /// <param name="isShown">Whether the part is visible, so that the view has to be notified.</param>
    public void Refresh(bool isShown = true)
    {
        Forget();
        if (isShown)
        {
            OnPropertyChanged(string.Empty);
        }
    }

    /// <summary>Discards earlier results.</summary>
    protected virtual void Forget()
    {
    }

    /// <summary>Returns the property's previous list if the contents are the same.</summary>
    protected IReadOnlyList<T> Keep<T>(IEnumerable<T> items, [CallerMemberName] string name = "")
    {
        IReadOnlyList<T> now = [.. items];
        if (_lists.GetValueOrDefault(name) is IReadOnlyList<T> before && before.SequenceEqual(now))
        {
            return before;
        }

        _lists[name] = now;
        return now;
    }

    protected string Text(LocalizedName name) => name.In(Maps.Language);
}

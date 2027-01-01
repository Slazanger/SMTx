using System.Runtime.CompilerServices;
using CommunityToolkit.Mvvm.ComponentModel;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Core.Universe;

namespace SMTx.App.Details;

/// <param name="Copy">What a button beside it copies. Null for no button.</param>
public sealed record Fact(string Label, string Value, string? Copy = null)
{
    /// <summary>The standing towards an alliance in the value. Null without one.</summary>
    public NameMark? Mark { get; init; }

    /// <summary>What that button says.</summary>
    public string CopyText => $"{Strings.CopyValue}: {Label}";
}

/// <summary>What the panel knows about one subject. Its tabs show what they need of each, and the panel says when to look again.</summary>
public abstract class DetailsPart(MapWorkspace maps, Navigation navigation) : ObservableObject
{
    // What the lists said last. One that says the same again is the same object, so that nobody draws it again.
    private readonly Dictionary<string, object> _lists = [];

    protected MapWorkspace Maps { get; } = maps;

    protected Navigation Navigation { get; } = navigation;

    /// <summary>The system that the panel is about.</summary>
    protected SolarSystem? System => Navigation.Selected is { } id ? Maps.Data.Find(id) : null;

    /// <summary>Something it is made of is different now.</summary>
    /// <param name="isShown">Somebody sees it, and has to be told.</param>
    public void Refresh(bool isShown = true)
    {
        Forget();
        if (isShown)
        {
            OnPropertyChanged(string.Empty);
        }
    }

    /// <summary>Lets go of what was worked out before.</summary>
    protected virtual void Forget()
    {
    }

    /// <summary>The list that a property gave last if it says the same.</summary>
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

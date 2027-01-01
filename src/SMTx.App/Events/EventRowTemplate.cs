using Avalonia.Controls;
using Avalonia.Controls.Templates;

namespace SMTx.App.Events;

/// <summary>Uses one template for systems and another for events, and reuses the controls for the next row of the same kind.</summary>
public sealed class EventRowTemplate : IRecyclingDataTemplate
{
    private const string GroupClass = "group";

    public IDataTemplate? Event { get; set; }

    public IDataTemplate? Group { get; set; }

    public bool Match(object? data) => data is IEventRow;

    public Control? Build(object? param) => Build(param, null);

    public Control? Build(object? data, Control? existing)
    {
        bool isGroup = data is EventGroup;
        if (existing is not null && existing.Classes.Contains(GroupClass) == isGroup)
        {
            return existing;
        }

        var made = (isGroup ? Group : Event)?.Build(data);
        if (isGroup)
        {
            made?.Classes.Add(GroupClass);
        }

        return made;
    }
}

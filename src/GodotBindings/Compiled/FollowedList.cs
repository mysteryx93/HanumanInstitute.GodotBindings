using System.Collections.Specialized;

namespace HanumanInstitute.GodotBindings.Compiled;

// The list that a binding shows, whose changes it follows. Another list can replace it.
internal class FollowedList<T>(Action changed)
{
    internal IReadOnlyList<T>? Items { get; private set; }

    // Follows another list, or none. The same list stays followed.
    internal void Follow(IReadOnlyList<T>? next)
    {
        if (ReferenceEquals(Items, next))
        {
            return;
        }
        if (Items is INotifyCollectionChanged previous)
        {
            previous.CollectionChanged -= Changed;
        }
        Items = next;
        if (next is INotifyCollectionChanged changes)
        {
            changes.CollectionChanged += Changed;
        }
    }

    private void Changed(object? sender, NotifyCollectionChangedEventArgs args)
    {
        MainThread.Require("Apply collection mutations on the Godot main thread.");
        changed();
    }
}

namespace HanumanInstitute.GodotBindings.Compiled;

// Tells which items of a list are selected, for every control that shows one: the key of an item is the item itself,
// or the value that ItemValuePath reads. A null selection matches an item whose key is null, such as a None entry.
// A list that shows one selection shows the first match.
internal readonly struct ItemKey<T>(Func<BindingObserver, T, object?>? read)
{
    // Whether the key can change while the item stays in the list.
    internal bool CanChange => read != null;

    internal object? Read(BindingObserver watch, T item) => read == null ? item : read(watch, item);

    internal bool Matches(BindingObserver watch, object? selected, T item) => Equals(selected, Read(watch, item));
}

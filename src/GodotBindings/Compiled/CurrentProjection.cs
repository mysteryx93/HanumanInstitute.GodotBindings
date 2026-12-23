namespace HanumanInstitute.GodotBindings.Compiled;

// Holds the projection of the list that a path reaches now. It belongs here before it shows its first item,
// so that one that fails is still released, and is made again when the path is read again.
internal class CurrentProjection<T, TProjection>(Func<IReadOnlyList<T>, TProjection> create) : IDisposable
    where TProjection : ListProjection<T>
{
    internal IReadOnlyList<T>? List { get; private set; }

    internal TProjection? Value { get; private set; }

    // Whether the list is the one that shows, whole.
    internal bool Shows(IReadOnlyList<T>? list) => ReferenceEquals(List, list) && Value is not { IsOutdated: true };

    // Releases the projection and shows another list, or none.
    internal void Show(IReadOnlyList<T>? list)
    {
        Dispose();
        if (list != null)
        {
            Value = create(list);
            List = list;
            Value.Start();
        }
    }

    public void Dispose()
    {
        var previous = Value;
        Value = null;
        List = null;
        previous?.Dispose();
    }
}

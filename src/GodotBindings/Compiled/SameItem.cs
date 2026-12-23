namespace HanumanInstitute.GodotBindings.Compiled;

// Tells whether two values are the same object, or the same value for a value type.
internal static class SameItem<T>
{
    internal static IEqualityComparer<T> Comparer { get; } = typeof(T).IsValueType
        ? EqualityComparer<T>.Default
        : (IEqualityComparer<T>)(object)ReferenceEqualityComparer.Instance;
}

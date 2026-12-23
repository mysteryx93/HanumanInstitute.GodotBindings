namespace HanumanInstitute.GodotBindings;

/// <summary>
/// Draws each item of a bound list with one of several MultiMeshes, such as one mesh per kind of animal.
/// data_items on a node whose children are MultiMeshInstance3D or MultiMeshInstance2D nodes names it with Instance=.
/// </summary>
/// <typeparam name="T">The type of the list items.</typeparam>
public interface IMultiMeshSelector<in T> : IMultiMeshTemplate<T>
{
    /// <summary>
    /// Gets the name of the child MultiMeshInstance3D or MultiMeshInstance2D that draws an item, or null to leave it out.
    /// The binding asks again after the item raises PropertyChanged, and moves the item when the answer changes.
    /// </summary>
    /// <param name="item">The item to draw.</param>
    /// <returns>The name of a child of the bound node, or null.</returns>
    string? Select(T item);
}

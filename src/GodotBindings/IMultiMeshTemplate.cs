namespace HanumanInstitute.GodotBindings;

/// <summary>
/// Draws each item of a bound list as one instance of a MultiMesh, in place of an item scene.
/// data_items on a MultiMeshInstance3D or MultiMeshInstance2D names it with Instance=, and the binding creates it once.
/// An instance is written when its item is added, and again after the item raises PropertyChanged.
/// </summary>
/// <typeparam name="T">The type of the list items.</typeparam>
public interface IMultiMeshTemplate<in T>
{
    /// <summary>
    /// Writes an item into its instance. Values that are not written keep their last value.
    /// A new instance starts with the identity transform, a white color and zero custom data.
    /// </summary>
    /// <param name="item">The item to draw.</param>
    /// <param name="instance">The instance of the item in the MultiMesh buffer.</param>
    void Write(T item, MultiMeshInstanceWriter instance);
}

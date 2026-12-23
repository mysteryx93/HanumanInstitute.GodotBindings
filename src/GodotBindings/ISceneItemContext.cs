namespace HanumanInstitute.GodotBindings;

/// <summary>
/// Supplies the parent model to a row control that needs collection-level interactions.
/// </summary>
public interface ISceneItemContext<in T>
{
    /// <summary>
    /// Receives the context before the item enters the scene tree.
    /// </summary>
    void BindContext(T context);
}

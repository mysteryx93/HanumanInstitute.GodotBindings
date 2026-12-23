namespace HanumanInstitute.GodotBindings;

/// <summary>
/// Gives a partial Godot control typed access to its model: the methods it marks with Subscribe, OnModelBound and BindModel.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public class BindViewAttribute(Type modelType) : Attribute
{
    /// <summary>
    /// Gets the type supplied by the caller.
    /// </summary>
    public Type ModelType { get; } = modelType;
}

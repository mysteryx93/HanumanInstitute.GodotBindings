namespace HanumanInstitute.GodotBindings;

/// <summary>
/// Names a property after whose change a command binding asks the Can method of its model method again,
/// such as CanSave for a button bound to Save.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public class DependsOnAttribute(string name) : Attribute
{
    /// <summary>
    /// Gets the name of the property.
    /// </summary>
    public string Name { get; } = name;
}

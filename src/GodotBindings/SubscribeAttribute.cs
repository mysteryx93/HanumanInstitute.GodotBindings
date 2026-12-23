namespace HanumanInstitute.GodotBindings;

/// <summary>
/// Calls a view method on the Godot thread for each occurrence of a model event.
/// A dotted path such as "Current.Hit" follows the object its properties currently reach.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public class SubscribeAttribute(string eventName) : Attribute
{
    /// <summary>
    /// Gets the model event name, or a property path ending with the event name.
    /// </summary>
    public string EventName { get; } = eventName;
}

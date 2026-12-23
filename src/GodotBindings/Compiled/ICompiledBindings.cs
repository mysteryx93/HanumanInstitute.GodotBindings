namespace HanumanInstitute.GodotBindings.Compiled;

/// <summary>
/// Contributes a control script's generated subscriptions to its scene binding lifetime.
/// </summary>
[System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
public interface ICompiledBindings<in T>
{
    /// <summary>
    /// Connects the subscriptions to the supplied model.
    /// </summary>
    void Configure(BindingScope scope, T model);
}

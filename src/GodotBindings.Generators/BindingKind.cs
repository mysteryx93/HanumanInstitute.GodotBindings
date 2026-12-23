namespace HanumanInstitute.GodotBindings.Generators;

/// <summary>
/// The kinds of binding that scene metadata declares on a control.
/// </summary>
internal enum BindingKind
{
    /// <summary>
    /// A control property bound to a model property, from data_bind.
    /// </summary>
    Property,

    /// <summary>
    /// A command invoked by a control signal, from data_command.
    /// </summary>
    Command,

    /// <summary>
    /// A list displayed with an item scene, from data_items.
    /// </summary>
    Items,

    /// <summary>
    /// A model displayed with its own scene, from data_content.
    /// </summary>
    Content
}

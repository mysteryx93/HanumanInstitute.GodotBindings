using System.ComponentModel;

namespace HanumanInstitute.GodotBindings.Compiled;

/// <summary>
/// Describes a running binding, as the debugger of the editor lists it.
/// </summary>
/// <param name="Node">The path of the node from the root of the game.</param>
/// <param name="Name">The name of the metadata, such as data_bind.</param>
/// <param name="Declaration">The text of the metadata.</param>
/// <param name="Value">The value on the node, as text.</param>
/// <param name="State">Active, No value, Null, or the message of the last failure.</param>
[EditorBrowsable(EditorBrowsableState.Never)]
public record BindingState(string Node, string Name, string Declaration, string Value, string State);

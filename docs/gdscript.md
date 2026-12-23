# GDScript and Add-ons

The model is C#, and the view can be anything that Godot shows.

| | Supported |
| --- | --- |
| Bind the Godot properties and signals of a node with a GDScript script | Yes |
| Bind the variables and signals that the script declares | Yes |
| Bind controls from add-ons, in C#, GDScript or a native extension | Yes |
| Models or converters in GDScript | No |
| Starting a binding from GDScript | No |
| Godot without .NET | No |

## GDScript scripts

Use the names that the script declares:

```gdscript
extends ProgressBar

signal emptied

@export var glow := 0.0:
    set(value):
        glow = value
        queue_redraw()
```

```ini
[node name="Health" type="ProgressBar" parent="."]
script = ExtResource("1")
metadata/data_bind = "Health"
metadata/data_bind_glow = "Heat"
metadata/data_command_emptied = "DefeatCommand"
```

For a variable that the player edits, name the signal that reports it:

```ini
metadata/data_bind_rating = "Rating | Signal=rating_changed"
```

The build checks the model side of these bindings, but doesn't read GDScript. It accepts any name on a node with a GDScript script, and a debug run of the game warns about a name that the node doesn't have. On nodes without a script or with a C# one, a wrong name is a build error.

A command receives the first argument of the signal, converted to the type it expects. A value that Godot can't store, such as a `decimal` or a class that isn't a Godot object, is a build error.

A GDScript script doesn't receive the model. Bind each value it needs to one of its variables.

## Native extensions

The build doesn't know the types that an extension adds to Godot, such as one written in C++ or Rust. Set `data_node_type` to the Godot class that they extend:

```ini
[node name="Chart" type="FancyChart" parent="."]
metadata/data_node_type = "Control"
metadata/data_bind_visible = "HasData"
metadata/data_bind_samples = "Samples"
```

The properties of `Control` are checked by the build. Those of the extension are found by name while the game runs, as for GDScript.

## Your own metadata

Bindings use the names that start with `data_`. If your game or an add-on already stores something else under such a name, the build gives warning `GDB005`. Add it to `NoWarn` to keep both. Names that start with `data_bind_` or `data_command_` are always bindings.

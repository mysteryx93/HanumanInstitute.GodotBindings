# Editor Add-on

The add-on edits the bindings of a node in the Inspector, and shows what they do while the game runs. It is optional: it writes the same metadata as you would, and an exported game doesn't use it. To leave its files out of the export as well, add `addons/godot_bindings/*` to the exclude filter of the export preset.

Download `GodotBindings.Editor.zip` from the [release](https://github.com/mysteryx93/HanumanInstitute.GodotBindings/releases) that matches your package, extract it to the folder of your project, and turn on **Godot Bindings** in **Project Settings > Plugins**.

## Edit bindings

Select a node to see its bindings under **Bindings**, at the top of the Inspector.

- **Add** offers what the node supports: its main property, its other properties, its signals, and lists or nested scenes where they apply.
- Each option of a binding has its own field. An option that the add-on doesn't know, or that you wrote by hand, stays as it is.
- Clearing a binding removes its metadata. Each change can be undone.

A binding inherited from a base scene shows in gray. Edit it to replace it in this scene. Clearing the replacement brings the inherited one back.

## Suggestions

As you type, the add-on suggests the properties of your model with their types, its commands, and the models for `data_type`.

The names come from the last build, even one that stopped on a wrong binding. A syntax error keeps those of the build before.

In a new scene, set `data_type` to get suggestions before the first build. Only your own types are suggested, but you can type any path.

The build writes the names to `.godot/godot_bindings`. A project that sets `CompilerGeneratedFilesOutputPath` to another folder has no suggestions.

## Watch a running game

When you run the game from the editor, the **Bindings** tab of the debugger lists the bindings of the running scenes, up to 1,000:

| Column | Shows |
| --- | --- |
| Node | The path of the node, which you can click to select |
| Binding | The name of the metadata and its text, such as `data_bind = Leader.Name` |
| Value | The value on the node, as text |
| State | `Active`, `No value`, `Null`, or the error of the last failure, until the binding works again |

The list updates twice per second, and costs nothing while the tab is closed.

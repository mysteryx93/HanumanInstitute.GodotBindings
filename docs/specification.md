# Binding Specification

Status: draft for review. Every rule is implemented.

This document defines the `data_` metadata of a Godot scene and what an engine does with it. The C# engine is the first implementation. Rules marked **.NET** depend on the language, and another engine could replace them.

## 1. Scope

The model is C#. The view can be anything Godot can show. The engine depends on GodotSharp and on the localization library.

Supported:

- Any `Node`, with a C# script, a GDScript script or none, or from a native extension.
- Properties and signals of the node, and those its script declares.
- Models that raise .NET change events, and C# resources that emit `changed`.

Not supported:

- models, converters or calls to the engine written in GDScript.
- Passing a model to a GDScript script. Bind its variables instead.
- Godot without .NET.
- Dialogs, navigation, focus and page transitions. MvvmDialogs adds them with its own `view_` metadata.

The editor add-on edits this metadata and shows running bindings. It is never required, stores nothing else, and an exported game doesn't use it.

## 2. Metadata

Every value is a string, except where noted.

On the scene root:

| Key | Value |
|---|---|
| `data_type` | The type of the model that the scene displays. Required with any other metadata |
| `data_parent` | The type of the model of the scene that holds this one |

On any node:

| Key | Value |
|---|---|
| `data_bind` | Binds the main property of the node |
| `data_bind_<property>` | Binds a named property |
| `data_command` | Runs a command when a button is pressed |
| `data_command_<signal>` | Runs a command on a named signal |
| `data_items` | Displays a list |
| `data_content` | Displays an object in the scene of its type |
| `data_context` | Gives its model to a nested scene or to a node script |
| `data_errors` | Displays the validation errors of a property |
| `data_node_type` | The Godot type of the node, when the build can't find it |

`<property>` and `<signal>` are the names that Godot uses, such as `tooltip_text` and `text_submitted`. They are the names in the Inspector's tooltips, in GDScript and in the documentation of Godot. A C# script's own members keep the name they have in C#, as Godot exposes them unchanged.

Rules:

- An unknown key is an error when it starts with `data_bind_` or `data_command_`, and a warning for any other `data_` name. Keys without the prefix are ignored.
- The build finds `<property>` and `<signal>` on the C# type of the node, first by the exact name of a member of the script, then by Godot's name converted to C#, ignoring case.
- A node with a GDScript script, or from a native extension, also accepts a name that its C# type doesn't have. The engine then reads, writes or connects it by name through Godot, and knows nothing else about the language. This is the only way it reaches such a member.
- Binding the same property or signal of a node twice is an error.
- A scene inherits the metadata of its base scene. The same key on the same node replaces the inherited value.

### Main property

| Node | Property | Edited by the player |
|---|---|---|
| `LineEdit`, `TextEdit` | `text` | Yes |
| `Range`, such as `Slider` or `SpinBox` | `value` | Yes, except progress bars |
| `CheckBox`, `CheckButton` | `button_pressed` | Yes |
| `OptionButton` | `selected` | Yes |
| `ColorPicker`, `ColorPickerButton` | `color` | Yes |
| `TabContainer`, `TabBar` | `current_tab` | Yes |
| `FoldableContainer` | `folded` | Yes |
| `TextureRect` | `texture` | No |
| Others | `text` | No |

## 3. Syntax

```
declaration = source { "|" option }
option      = name "=" value  |  "res://" path
```

Space around `|` and at both ends is ignored. In a value, `\|` is a `|` and `\\` is a `\`. An option declared twice, or one the key doesn't support, is an error.

### Paths

| Path | Reads |
|---|---|
| `Name` | A property of the model |
| `Party.Leader.Name` | A property of the object that another property holds |
| `Party[0]`, `Stats[Strength]` | An item by position, or a value by key |
| `.` | The model itself |
| `!IsBusy` | The reverse of a `bool`, in both directions |
| `parent.IsTrading` | The model of the scene that holds this one, whose type `data_parent` declares |
| `%Details.button_pressed` | A property of another node in this scene, by its unique name |

`%Name` is Godot's own syntax for a node with a unique name. The property after it uses the name that Godot uses. The binding follows it when the node has a signal that reports its change, as in the table above; otherwise it is an error. It only displays.

`parent` in lowercase is a keyword. A path has no operators or calls. A later version can add them without changing the meaning of a path.

### Several values

Commas separate up to 7 sources, such as `Name, Level`. A format or a converter combines them. They only display. When any of them has no value, the result is no value. A null one is empty in a format, so without a converter, `TargetNullValue` is an error.

## 4. Values

Reading a source has one of four results:

| Result | When | Shows |
|---|---|---|
| Value | The path reaches a value | The value |
| Null | The path reaches null | `TargetNullValue`, or else nothing |
| No value | An object along the path is null, an index is past the end, or a key is missing | `FallbackValue`, or else nothing |
| Failure | A getter or a converter throws | What it showed before, and an error is reported |

- **Nothing** is an empty text, no resource, null for a property of a script that accepts it, or else the value written in the scene.
- A converter receives null when its source type accepts it. When it doesn't, or when the converter returns null, the result is null.
- `TargetNullValue` and `FallbackValue` are shown as written, without converter or format.

Then, in order: converter, format, translation, and conversion to the type of the property. Numbers convert between their types, and an enum to its number.

A binding writes a property only when it holds another value.

### Options of `data_bind`

| Option | Value |
|---|---|
| `Mode` | `OneWay`, `TwoWay`, `OneTime` or `OneWayToSource`. By default, `TwoWay` when the player can edit the property and the model accepts it |
| `Signal` | The signal that reports an edit |
| `Delay` | Milliseconds without another edit before writing, such as for a search box |
| `Target` | A Godot property path, such as `theme_override_colors/font_color` or `material:shader_parameter/glow`. The name in the key is then only a label |
| `Converter`, `ConverterParameter` | **.NET**. See Converters below |
| `TargetNullValue`, `FallbackValue` | See above |
| `Format`, `Plural`, `Context` | See Text and translation below |
| `Culture` | **.NET**. A culture name, or `Invariant`. By default, the one last set with the language, or the current culture |

A value in an option is written as text, a number, `true` or `false`, the name of an enum value, `#rrggbb`, a vector as `1, 2`, or a `res://` path, according to the type it is for.

### Converters

**.NET**:

- `IBindingConverter<TSource, TTarget>` displays. `ITwoWayBindingConverter<TSource, TTarget>` derives from it and adds `ConvertBack`.
- `ConverterParameter` is the only argument of the constructor, as a literal of its type.
- Without `Format`, the converter returns the type of the property. With it, any type, and the format places the result. The items of a tuple are several values.
- Each binding creates its converter once.

## 5. Edits

1. The signal reports an edit, and the binding converts it and writes it to the model.
2. The control then shows the value that the model accepted.
3. A text that doesn't convert, or a converter that throws `FormatException`, writes nothing. The text stays while the player types. Enter or leaving the control shows the model's value again.

- A `LineEdit` or `TextEdit` writes on each change. `Signal=text_submitted` waits for Enter, and `Signal=focus_exited` for the player to leave.
- With `focus_exited` or `Delay`, pressing `ui_cancel` drops the edit and shows the model's value again. Enter or leaving the control writes a delayed edit at once, and so does the end of the binding. A `SpinBox` counts as left when the text box inside it loses the focus.
- The key press that drops an edit is consumed. A change of the source, or of the object that holds it, also drops an edit that isn't written. So does `ui_cancel` with a text that a `SpinBox` hasn't read yet. `Delay` excludes `Signal`.
- A signal that the binding itself causes, by writing a property or changing a list, is not an edit and runs no command.

## 6. Text and translation

`HanumanInstitute.GodotLocalization` owns this section, and works without the engine. The engine gives it a text, its values and the node, and listens for the change of language. It calls no translation function of Godot itself.

The library asks Godot for the translation, with the translation domain and the `auto_translate_mode` of the node, and places the values.

- `Format` is the text. Without braces, it is a translation key.
- `Format=Text` takes the value that the scene gives to the bound property, and the `translation_context` of the node unless `Context` is set. The build reports a text with neither a placeholder nor the form of a key: a single word without spaces, with an underscore or all in capitals.
- `Plural` is the plural form. The first value is the count, before any converter.
- `Context` tells apart equal texts with different translations.
- A format is translated before the values are placed. A value shown alone is translated as any text of the node. Inside a format, only enum values are.
- **.NET**: a placeholder is `{0}` with an optional .NET format, such as `{0:N0}`, in the culture of the binding.
- A translation that can't place its values shows the original text, and an error is reported.
- A localizer translates on any thread. The library takes one lock around its calls to Godot, including the change of locale, as Godot fails when they overlap.
- Bindings show their text again when the locale changes, or on request after a change of culture or domain.

## 7. Commands

`data_command` names an `ICommand` property or a method of the model, with no parameter or one.

| Option | Value |
|---|---|
| `Parameter` | A literal, converted to the type of the parameter |
| `ParameterPath` | A path |

- Without an option, the command receives the argument of the signal, converted to the type of its parameter when it declares one. A signal with several arguments requires an option.
- A button is disabled while its command can't run. When the property holds no command, it stays enabled.
- A method that takes a value type can't run without a value. It is an error when neither an option nor the signal gives one.
- A method `Can<Name>` that returns `bool` tells whether the method can run, and `[DependsOn]` which properties change the answer.
- When reading the command, its parameter or its availability fails, nothing runs until a change makes it succeed.

## 8. Lists and scenes

`data_items` takes a list, and optionally the scene of its items. Without a scene, each item uses the scene of its own type.

| Node | Displays |
|---|---|
| A container or another node | An item scene for each item, as children |
| `ScrollContainer` with `RowHeight` or `ItemWidth` | Only the item scenes in view |
| `TabContainer` | A page for each item, after those of the scene |
| `OptionButton`, `ItemList`, `TabBar`, `PopupMenu`, `MenuButton` | A text for each item |
| `MultiMeshInstance2D`, `MultiMeshInstance3D` | An instance for each item, drawn by a class |

| Option | Value |
|---|---|
| `SelectedItem`, `SelectedItems` | The property that holds the selection |
| `ItemValuePath` | The property of the item to compare with the selection |
| `ItemCommand` | The command to run with the pressed item |
| `ItemTextPath`, `ItemIconPath` | What to show for the item |
| `ItemTooltipPath`, `ItemDisabledPath` | The same, for the text lists and tabs that support it |
| `RowHeight`, `ItemWidth` | Sizes in view. `RowHeight=Auto` measures each row |
| `ContextPath` | The object to give to item scripts |
| `Instance` | The class that draws MultiMesh instances |

- A list only displays the selection. It changes `SelectedItem` when the player selects, and never because the list changed.
- When several items match, the first one shows as selected, also among item scenes.
- An item whose scene fails leaves an empty place. After the list fails to display, at first or on a change, the next change displays it whole again.
- An entry whose item fails to show its text does nothing until it shows.
- In a list of visible items only, the item that has the focus is kept while out of view.

`data_content` displays one object the same way, and `data_context` gives an object to a scene already in place. A scene that needs a model and has no `data_context` gives a warning; an empty value tells that code binds it.

### The scene of a type

A scene displays the type that its `data_type` declares, or else that of the scene it inherits. The name of a scene has no meaning.

The scene of an object is the one that declares its type, or else the nearest of its base classes. The scene of an interface is only shown where a binding names it, and an item that only such a scene could display gives a warning. A scene that only inherits its model is left out. When several declare the type, the last one given to `SceneRegistry.SetDefault` is used, and without one it is an error.

## 9. Changes

A binding follows each object along its paths:

- `INotifyPropertyChanged`, for one property or, with an empty name, for all.
- `INotifyCollectionChanged` for lists, and `Item[]` for an indexer.
- `INotifyDataErrorInfo` for `data_errors`.
- `Resource.changed`, for every property of a resource that raises no .NET event.

An object with none of these is read once. The engine never polls.

A property can change on any thread. The binding updates the node on the main thread, once for the changes made in the meantime. A list must change on the main thread; otherwise the code that changes it receives an exception.

## 10. Lifetime

- A binding starts when its scene is ready, stops when the scene leaves the tree, and starts again with the same model when it returns. Unbinding it ends that.
- A node has one model at a time. Binding another replaces it.
- A host, such as a dialog, can own the binding of a scene. Other code can't replace it then.
- While the editor watches, the engine gives the state of the bindings of the running scenes, including those that started before.
- After a binding ends or its object is replaced, no event from before arrives, even if the object comes back.
- Freeing a node, even while its model still raises events, is safe.

## 11. Errors

| When | What | Result |
|---|---|---|
| Build | Unknown bindings, options, types or members; types that don't convert; directions that can't work | Error, on the line of the scene |
| Build | Another unknown `data_` name; a nested scene without a context; an item that only the scene of an interface could display; a format without translation; a translation that can't place its values | Warning |
| Debug run | A `Target` path, or a member of a GDScript script or a native extension, that the node doesn't have | Warning, once |
| Run | A getter, converter, command check or item scene that throws | Godot error with the line of the scene, and another try on the next change |

A failure while displaying never reaches the code that changed the model. A mistake in calling the engine, such as from another thread, throws.

## 12. For other engines

An engine that reads the same scenes implements sections 2 to 11, replaces the rules marked **.NET**, and reports the options it doesn't support. It may check while the game runs what the C# engine checks in the build.

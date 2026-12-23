# Bindings

Bind the nodes of a scene to its model with metadata. To add it, select a node and choose **Add Metadata** in the Inspector, with the type `String`. The samples show it as saved in the `.tscn` file.

## Metadata

On the scene root:

**data_type**: The type of the model that the scene displays.

**data_parent**: The type of the model of the scene that holds this one, to bind to it with `parent`.

On any node:

**data_bind**: Binds a property.

**data_command**: Runs a [command](commands.md).

**data_items**: Displays a [list](lists.md).

**data_content**: Displays an object in [the scene of its type](scenes.md#content).

**data_context**: Gives its model to a nested scene or a node script.

**data_errors**: Displays validation errors.

**data_node_type**: The Godot type of the node, when the build [can't find it](gdscript.md#native-extensions).

## Properties

`data_bind` binds the main property of the node:

| Node | Property |
| --- | --- |
| Labels, buttons, text boxes | `text` |
| Sliders, spin boxes, progress bars | `value` |
| `CheckBox`, `CheckButton` | `button_pressed` |
| `OptionButton` | `selected` |
| `ColorPicker`, `ColorPickerButton` | `color` |
| `TextureRect` | `texture` |
| `TabContainer`, `TabBar` | `current_tab` |
| `FoldableContainer` | `folded` |

To bind another property, add its name, as Godot writes it. The Inspector shows this name in the tooltip of each property. A node can have several bindings.

```ini
metadata/data_bind = "Name"
metadata/data_bind_visible = "!IsBusy"
metadata/data_bind_tooltip_text = "SelectedItem.Description"
```

**The properties of your own controls keep their C# name, such as `data_bind_IsPoisoned`.**

Any node can be bound, including 2D and 3D nodes such as `Sprite2D` and `Label3D`.

## Paths

A path names a property of the model, as C# writes it.

| Path | Reads |
| --- | --- |
| `Name` | A property |
| `Leader.Name` | A property of the object in another property |
| `Party[0].Name` | An item of a list, by position |
| `Stats[Strength]` | A value of a dictionary, by text, number or enum name |
| `!IsBusy` | The reverse of a `bool` |
| `.` | The model itself, such as an item that is a text |
| `parent.IsTrading` | The model of the scene that holds this one |
| `%Details.button_pressed` | A property of another node of the scene |

The binding follows every object along the path. When `Leader` changes, the name of the new leader shows.

`parent` needs the type of that model, in `data_parent` on the root of the scene:

```ini
[node name="ItemSlot" type="Button"]
metadata/data_parent = "Inventory"

[node name="Price" type="Label" parent="."]
metadata/data_bind_visible = "parent.IsTrading"
```

`%Details` is a node that has **Access as Unique Name** turned on. Use it for what only matters on screen, such as a check box that shows a panel:

```ini
[node name="Stats" type="PanelContainer" parent="."]
metadata/data_bind_visible = "%Details.button_pressed"
```

It reads the properties that the player can edit, and only displays them.

A path can't calculate. Put `Health < MaxHealth` in a property of the model.

## Edits

A control that the player can edit also writes to the model: text boxes, sliders, spin boxes, check boxes, drop-downs, color pickers, tabs, and foldable containers. It then shows the value that the model accepted.

Numbers convert automatically, and an enum can bind to `selected` of an `OptionButton`. A text box can edit a number or a date, in the culture of the binding. A text that doesn't convert, such as `12x`, writes nothing. It stays while the player types, and Enter or leaving the box shows the model's value again.

A text box writes on each change. To write later, set one of these options:

**Signal**: Writes when the control emits this signal, instead of on each change. Any of its signals works, such as `text_submitted` for Enter, `focus_exited` for leaving the control, or `drag_ended` for releasing a slider. A property that you add to a control is only displayed, unless you name the signal that tells when the player changed it.

```ini
metadata/data_bind = "Name | Signal=focus_exited"
```

**Delay**: Waits for a pause in the edits before writing, such as in a search box. The value is in milliseconds. Pressing Enter or leaving the control writes immediately.

```ini
metadata/data_bind = "Search | Delay=300"
```

With `focus_exited` or `Delay`, the cancel key drops the edit, and so does a change of the property, or of the object that has it, in the model. When the scene closes, a delayed edit is written first.

## Options

Add options after a `|`. To place a `|` in an option, write `\|`.

**Format**: How to write the value in a text, such as `Format={0:N0} coins`. It takes .NET formats, and is [translated](localization.md#formats). `Format=Text` uses the text that the scene gives to the bound property, so the editor shows it and Godot collects it for translators.

**Plural**, **Context**: The plural form and the translation context of the format.

**Culture**: The culture of numbers and dates: a name such as `fr-FR`, or `Invariant`. By default, the [culture of the game](localization.md#cultures).

**FallbackValue**: What to show when the path has no value, because an object along it is null, an index is past the end, or a key is missing.

**TargetNullValue**: What to show when the value is null.

**Converter**, **ConverterParameter**: A class that [converts the value](converters.md).

**Mode**: `OneWay`, `TwoWay`, `OneTime` or `OneWayToSource`. By default, `TwoWay` for a control that the player can edit when the property has a setter, and `OneWay` for the others.

**Target**: A Godot property path to bind, such as a theme override or a shader parameter.

**Signal**, **Delay**: When an edit is written.

Write the value of an option as text, a number, `true` or `false`, the name of an enum value, a color such as `#ff8000`, a vector such as `1, 2`, or a `res://` path for a resource. The build converts it to the type it needs.

### Missing values

```ini
metadata/data_bind = "Guild.Name | FallbackValue=No guild | TargetNullValue=Unnamed guild"
```

| Path | Shows |
| --- | --- |
| `Guild` is null | No guild |
| `Guild.Name` is null | Unnamed guild |

Without these options, a text or a resource is cleared, and any other property returns to the value it has in the scene.

## Several values

Separate up to 7 paths with commas to show them together, with a format or a converter.

```ini
metadata/data_bind = "Name, Level | Format={0}, level {1}"
```

When any path has no value, the binding shows `FallbackValue`, or nothing. A null value is empty in the text, so `TargetNullValue` applies only to what a converter returns.

## Theme overrides and shader parameters

Metadata names can't contain a `/`. For a property whose name does, set the path in `Target`. The name after `data_bind_` is then only a label.

```ini
metadata/data_bind_tint = "Tint | Target=theme_override_colors/font_color"
metadata/data_bind_glow = "Heat | Target=material:shader_parameter/glow"
```

The build can't check that such a path exists. A debug run of the game warns about a wrong one, except in a resource that the node doesn't have yet.

Nodes that share a material show the same value. Turn on `resource_local_to_scene` for the material to give each scene its own.

## Validation

Set `data_errors` on a label to show the validation errors of a property, one per line. The label shows only while there are errors. The object that declares the property implements `INotifyDataErrorInfo`, as `ObservableValidator` does in CommunityToolkit.Mvvm.

```ini
[node name="NameErrors" type="Label" parent="."]
metadata/data_errors = "Character.Name"
```

Use `.` for the errors of the whole model.

## Changes

A binding updates when the object raises a .NET event, or is a Godot resource that emits `changed`:

| Object | Implements |
| --- | --- |
| A model, or an object it holds | `INotifyPropertyChanged` |
| A list | `INotifyCollectionChanged`, such as `ObservableCollection<T>` |
| A `Resource` | `EmitChanged()` in the setters of its properties |

Other objects are read once.

A resource can be a model that you edit in the Inspector:

```csharp
[GlobalClass]
public partial class PotionData : Resource
{
    [Export]
    public int Price
    {
        get => _price;
        set { _price = value; EmitChanged(); }
    }
    private int _price;
}
```

A binding writes to a node only when the node holds another value, so it doesn't move the caret of a text box in use. A property of your own must therefore return the state it controls.

### Threads

A model can raise `PropertyChanged` on any thread. The binding updates its node on the main thread, once for all the changes made in the meantime. Change lists on the main thread.

## Type names

Metadata that names a class, such as `data_type` or `Converter`, takes its short or full name. A short name is found:

- under the `RootNamespace` of the project, including its subnamespaces
- in the namespaces that a `global using` or a `<Using>` item imports
- in `HanumanInstitute.GodotBindings`

When two imported namespaces have the class, use the full name.

## Errors

| Code | Kind | Meaning |
| --- | --- | --- |
| GDB001 | Error | The metadata has a mistake, such as an unknown property, type or option |
| GDB002 | Warning | A nested scene [receives no model](scenes.md#nested-scenes) |
| GDB003 | Warning | A format [isn't translated](localization.md#checks) in some languages |
| GDB004 | Warning | A translation places a value that the binding doesn't have |
| GDB005 | Warning | A `data_` name is unknown, and may be a typo or belong to something else |
| GDB006 | Warning | A list or `data_content` finds no scene, as the one that fits [declares an interface](scenes.md#several-scenes-for-a-type) |

Each one points to the line in the scene. To silence a warning, add its code to `NoWarn` in the project.

When a getter, a converter or an item scene throws while the game runs, Godot logs the error with the line of the scene. The node keeps what it showed until the next change. The code that changed the model doesn't receive the exception.

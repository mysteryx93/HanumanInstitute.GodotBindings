# HanumanInstitute.GodotBindings

### Compile-time checked data binding for Godot C#

Bind scene nodes to your models from the editor, with two-way editing, lists, commands and translation.

> [!IMPORTANT]
> In development, with no package published yet. This documentation describes version 1, so that its design can be reviewed first.

The text box edits `Name`, the labels follow the model, and the button is disabled while `BuyCommand` can't run. `{0}` is the first value of the binding and `{1}` the second, so `Name, Level` shows as `Mira, level 3`. Only the first scene of a game needs a line of code. If you rename `Coins` in C#, the build fails with an error on that line of the scene.

```ini
[node name="Name" type="LineEdit" parent="."]
metadata/data_bind = "Name"

[node name="Coins" type="Label" parent="."]
text = "{0} coins"
metadata/data_bind = "Coins | Format=Text"

[node name="Summary" type="Label" parent="."]
text = "{0}, level {1}"
metadata/data_bind = "Name, Level | Format=Text"

[node name="Buy" type="Button" parent="."]
metadata/data_command = "BuyCommand"
```

## Why GodotBindings?

Without bindings, each screen needs a script that finds its nodes, copies values into them, and connects signals to copy them back. That code grows with the game, breaks when a node is renamed, and can't be tested without running the scene.

With bindings, the scene says what it shows. Your logic stays in plain C# classes that know nothing about nodes, so unit tests can run them, and a screen can be redesigned without touching them.

- **Checked by the build.** Names, types and options are verified against your C# classes.
- **Fast.** Bindings compile to C# without reflection. Updating a number or a label's text allocates nothing.
- **Made for games.** Long lists create only the visible rows, and thousands of entities can share one MultiMesh.
- **Godot's own.** Bindings are node metadata, and texts go through Godot's translations. Nodes with a GDScript script can be bound too.
- **Plain C# models.** No base class to inherit. A model announces its changes with the standard `INotifyPropertyChanged`.

## Packages

| Package | Contents | NuGet |
| --- | --- | --- |
| `HanumanInstitute.GodotBindings` | The binding engine. Includes the source generator that checks and compiles scenes, and the localization package | [![Bindings package](https://img.shields.io/nuget/vpre/HanumanInstitute.GodotBindings?logo=nuget)](https://www.nuget.org/packages/HanumanInstitute.GodotBindings) |
| `HanumanInstitute.GodotLocalization` | [Translation](docs/localization.md) for any Godot C# game: plurals, number and date formats, and language switching | [![Localization package](https://img.shields.io/nuget/vpre/HanumanInstitute.GodotLocalization?logo=nuget)](https://www.nuget.org/packages/HanumanInstitute.GodotLocalization) |

Requires Godot .NET 4.7 and .NET 10, or later.

## Documentation

- [Getting started](docs/getting-started.md): Bind a first scene.
- [Bindings](docs/bindings.md): Properties, paths, edits, options and errors.
- [Converters](docs/converters.md): Show a value in another form.
- [Commands](docs/commands.md): Run methods and commands from buttons and signals.
- [Lists](docs/lists.md): Item scenes, drop-downs, tabs, and long lists.
- [Scenes](docs/scenes.md): Give scenes their models, nest them, and write node scripts.
- [Localization](docs/localization.md): Translate formats, plurals and C# texts.
- [Real-time games](docs/real-time.md): Values that change on every tick, thousands of entities, and smooth motion.
- [GDScript and add-ons](docs/gdscript.md): What can be bound, and what can't.
- [Coming from Avalonia](docs/avalonia.md): What has the same name, and what differs.
- [Editor add-on](docs/editor.md): Edit bindings in the Inspector, and watch them while the game runs.
- [Specification](docs/specification.md): The exact rules of the metadata.

## MVVM, dialogs and navigation

[HanumanInstitute.MvvmDialogs](https://github.com/mysteryx93/HanumanInstitute.MvvmDialogs) builds on top of GodotBindings to add dialogs, message boxes, file pickers and page navigation.

## License

[MIT License](LICENSE.md)

## Author

[Etienne Charland](https://www.hanumaninstitute.com) — Coherence Programming | Reality Engineering | Soul Architect

[Consulting services available — including a free architectural coherence scan.](https://github.com/mysteryx93/Coherent-Agent-Architecture/blob/main/consulting/consulting.md)

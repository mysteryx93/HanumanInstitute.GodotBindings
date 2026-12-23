# Godot Bindings

**Compile-time checked data binding for Godot C#**

## Why GodotBindings?

Without bindings, each screen needs a script that finds its nodes, copies values into them, and connects signals to copy them back. That code grows with the game, breaks when a node is renamed, and can't be tested without running the scene.

With bindings, the scene says what it shows. Your logic stays in plain C# classes that know nothing about nodes, so unit tests can run them, and a screen can be redesigned without touching them.

- **Checked by the build.** Names, types and options are verified against your C# classes.
- **Fast.** Bindings compile to C# without reflection. Updating a number or a label's text allocates nothing.
- **Made for games.** Long lists create only the visible rows, and thousands of entities can share one MultiMesh.
- **Godot's own.** Bindings are node metadata, and texts go through Godot's translations. Nodes with a GDScript script can be bound too.
- **Plain C# models.** No base class to inherit. A model announces its changes with the standard `INotifyPropertyChanged`.

[Full documentation](https://github.com/mysteryx93/HanumanInstitute.GodotBindings/#readme)

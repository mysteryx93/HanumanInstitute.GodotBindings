# GodotBindings

- `docs/specification.md` defines the metadata. Change it before the code when a rule changes, and keep the guides in `docs/` in step.
- `GodotLocalization` doesn't know the bindings. The engine calls no translation function of Godot itself.
- `GodotBindings.Editor` is the add-on, in GDScript. It only writes metadata, and it must work while the C# code of a game doesn't build.
- `docs/` promises what the tests check. In `GodotBindings.Tests/Contracts` each promise has its own small scene, so one that the build refuses fails alone.
- Neither package knows MvvmDialogs, dialogs or navigation.
- The engine reaches members that C# doesn't know, such as those of GDScript, by name through Godot only. Don't add code for a language or an add-on.
- Use Avalonia's names for binding ideas, and Godot's for nodes.
- Run `dotnet msbuild src/Test.proj` for the generator tests. Add `-t:Localization`,
  `-t:Editor` or `-t:Godot` for the suites that run inside Godot, with `GODOT_BIN` set to a
  Godot build with .NET support. The `Godot` one opens a window on each renderer.

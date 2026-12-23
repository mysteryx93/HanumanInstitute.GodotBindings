# Scenes

Each scene displays one type of model, known when the project builds.

## The model of a scene

Set `data_type` on the root of each scene that has bindings.

```ini
[node name="ItemSlot" type="Button"]
metadata/data_type = "Item"
```

[Type names](bindings.md#type-names) explains when the short name is enough.

An inherited scene displays the model of its base scene, unless it sets its own. It also inherits the other metadata, which you can replace on each node.

### Several scenes for a type

Lists and `data_content` find the scene that declares the type of the object. An inherited scene that doesn't set `data_type` is not considered. When no scene declares it, they use the one of its nearest base class. A scene that declares an interface shows only where a binding names it, and the build gives warning `GDB006` when nothing else fits.

When several scenes declare the same type, name the one to use in the binding, or choose the default when the game starts. The last choice applies:

```csharp
SceneRegistry.SetDefault(typeof(Item), "res://ItemSlot.tscn");
```

### Models in a separate library

To test the models without the engine, keep them in a class library that doesn't reference Godot. If its folder is inside the Godot project, add an empty `.gdignore` file to it and exclude it from the Godot project file.

```xml
<ItemGroup>
  <Compile Remove="Models/**/*.cs" />
  <ProjectReference Include="Models/MyGame.Models.csproj" />
</ItemGroup>
```

## GeneratedScenes

The build generates a member for each scene in `GeneratedScenes`, by folder. Use it to create or bind a scene from code.

```csharp
var view = GeneratedScenes.Views.EditView.CreateScene();
GeneratedScenes.Views.EditView.Bind(view, model);
AddChild(view);
```

Characters that aren't valid in C# become `_`. To end the bindings while the scene stays, call `SceneBinding.Unbind(view)`.

The types in `HanumanInstitute.GodotBindings.Compiled` serve the generated code only, and can change in any version.

## Nested scenes

Set `data_context` on a scene placed inside another one to give it a model.

```ini
[node name="Leader" parent="." instance=ExtResource("1")]
metadata/data_context = "Party.Leader"
```

Use `.` to pass the model of the outer scene. Without `data_context`, the bindings of the nested scene don't run, and the build gives warning `GDB002`. When code binds the scene, set it to an empty text to silence the warning.

### Content

To display an object whose type can change, such as the step of a wizard, set `data_content` on a container or another node. It creates the scene of the object, replaces it when the property changes, and removes it on null.

```ini
[node name="Step" type="PanelContainer" parent="."]
metadata/data_content = "CurrentStep"
```

To always use the same scene, add its path: `CurrentStep | res://StepView.tscn`.

## Node scripts

When metadata isn't enough, such as for a node that draws itself, add `[BindView]` to its script to receive the model.

```csharp
[BindView(typeof(IWorldView))]
public partial class WorldCanvas : Control
{
    private IWorldView? _world;

    partial void OnModelBound(IWorldView model) => _world = model;

    [Subscribe(nameof(IWorldView.Stepped))]
    private void OnStepped() => QueueRedraw();
}
```

In the scene, set `data_context` on the node to choose its model. A script on the root of a scene receives the model of the scene. For a node that you create in code, call `BindModel(model)`, and `UnbindModel()` to release it.

`[Subscribe]` calls the method on the main thread each time the event occurs, with the arguments of the event if the method takes them. `[Subscribe("Current.Stepped")]` follows the object in the `Current` property. An abstract base class can declare subscriptions without `[BindView]`.

To release what `OnModelBound` set up, implement `partial void OnModelUnbound(IWorldView model)`. It runs when the model is replaced and when the node leaves the tree. Bind another model after it returns, not from it.

## Lifetime

Bindings start when the scene is ready, stop while it is out of the scene tree, and start again with the same model when it returns, such as after `Reparent`. Freeing the scene ends them.

A node has one model at a time. Binding another one replaces it.

## Scenes in separate projects

A large game can split its scenes into several C# projects inside the Godot project folder. Use `Godot.NET.Sdk` for each one, and set `GodotProjectDir` to the folder of `project.godot`.

```xml
<PropertyGroup>
  <RootNamespace>Billing</RootNamespace>
  <GodotProjectDir>$(MSBuildProjectDirectory)/../</GodotProjectDir>
</PropertyGroup>
```

Reference it from the game's project, and exclude its folder there with `DefaultItemExcludes`.

> [!NOTE]
> Until Godot supports [scripts in referenced projects](https://github.com/godotengine/godot/pull/117452), it only finds C# scripts in the game's own project. To attach a node script from another project, inherit it in the game's project and attach that script.

## Mods and DLC

A resource pack can replace a scene of the game by providing one at the same path. Its bindings keep working if the bound nodes keep their names and parents.

A pack can also bring new scenes, with a C# assembly for their models. Build it against the same version of GodotBindings as the game, and load it into the game's load context.

```csharp
ProjectSettings.LoadResourcePack(packPath);
var context = AssemblyLoadContext.GetLoadContext(GetType().Assembly)!;
var assembly = context.LoadFromAssemblyPath(assemblyPath);
RuntimeHelpers.RunModuleConstructor(assembly.ManifestModule.ModuleHandle);
```

The last line registers the new scenes, for lists and `data_content`.

> [!NOTE]
> Until Godot fixes [issue 75352](https://github.com/godotengine/godot/issues/75352), C# scripts attached to the new scenes don't load. Their bindings still work.

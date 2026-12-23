# Real-time Games

How to use bindings for state that changes on every physics tick, what each update costs, and how to keep motion smooth.

## Choosing a layer

| State | Where it lives | How it is drawn |
| --- | --- | --- |
| Menus, settings, inventory, results | Model | Bindings |
| Rules: phase, score, laps, penalties | Model | Bindings |
| HUD values, weather | Model | Bindings, once per tick |
| Up to hundreds of entities | A model each | Bound item scenes |
| Thousands of entities | A model each, or arrays | MultiMesh instances |
| Physics bodies | Godot's physics, sampled into a model | The body's own node |
| Cameras, particles, waves, swaying trees | Nodes and shaders | Nodes and shaders, on every frame |

Keep in the model what the rules, the HUD or a test needs to know. Leave to the engine what only exists to be seen.

## The tick

Advance the game from `_PhysicsProcess`, and raise its events after each tick, once the new state is complete.

When the physics moves an object, its node leads. Let the node report its state with a signal after each tick, and bind that property with `OneWayToSource`. What the rules decide goes back through ordinary bindings.

```ini
[node name="RaceCar" type="RigidBody3D"]
script = ExtResource("1")
metadata/data_type = "Racer"
metadata/data_bind_Sample = "Sample | Mode=OneWayToSource | Signal=Stepped"
metadata/data_bind_Controls = "Controls"
metadata/data_bind_Grip = "Grip"
```

```csharp
public partial class RaceCar : RigidBody3D
{
    public event Action? Stepped;

    public CarSample Sample { get; private set; }
    public DriveInput Controls { get; set; }
    public float Grip { get; set; } = 1;

    public override void _IntegrateForces(PhysicsDirectBodyState3D state)
    {
        Sample = new CarSample(state.Transform, state.LinearVelocity);
        Stepped?.Invoke();
        state.LinearVelocity = Drive(state, Controls, Grip);
    }
}
```

The script of the race scene advances the game:

```csharp
public override void _PhysicsProcess(double delta) => _race.Tick((float)delta);
```

`Tick` reads the sample of each car, applies the rules, and sets the controls and the HUD. Godot runs `_IntegrateForces` before `_PhysicsProcess`, so the controls apply on the next tick. As the model only sees samples, a test can drive it with simulated cars.

When a model must wait for an animation, such as a knockout before the result dialog, copy the [Playback](https://github.com/mysteryx93/HanumanInstitute.MvvmDialogs/tree/master/samples/Godot/Playback) helper from the demos.

## Property toolkits

The cost of one change with a listener attached, as a binding has:

| Property | Allocated | Time |
| --- | --- | --- |
| CommunityToolkit.Mvvm `[ObservableProperty]` | 0 B | 20 ns |
| A value derived from it in `OnSpeedChanged` | 0 B | 40 ns |
| `WhenAnyValue` on one or two CommunityToolkit.Mvvm properties | 0 B | 80–120 ns |
| ReactiveUI `[Reactive]` | 32 B | 110 ns |
| A ReactiveUI property derived with `ToProperty` | 64 B | 120–290 ns |

Measured over a million changes with CommunityToolkit.Mvvm 8.4.2, ReactiveUI 28.0.0 and .NET 10.

Either toolkit works for menus and screens. For state that changes on every tick, use CommunityToolkit.Mvvm properties. ReactiveUI can still combine them:

```csharp
public partial class Car : ObservableObject
{
    public Car() =>
        this.WhenAnyValue(x => x.Speed, x => x.Wetness, (speed, wetness) => speed > 50 && wetness > .3f)
            .Subscribe(x => IsSliding = x);

    [ObservableProperty]
    public partial float Speed { get; set; }

    [ObservableProperty]
    public partial float Wetness { get; set; }

    [ObservableProperty]
    public partial bool IsSliding { get; private set; }
}
```

Import `ReactiveUI.Binding` for `WhenAnyValue` and `ReactiveUI.Primitives` for `Subscribe`, and declare the properties as `partial`. `WhenAnyValue` can't follow a property that CommunityToolkit.Mvvm generates from a field: the project builds, but the call throws.

## Garbage

A garbage collection can cost a frame, so avoid allocations in the code that runs on every tick.

A binding allocates nothing when it updates a number, a vector or the text of a label. These do:

**Text**: Formatting creates a new string on every change. Bind the number, rounded to what the player sees, such as an `int` speed: the property then changes only when the text does. Update slow values, such as standings, a few times per second.

**Shader parameters**: Passing a name as a `string` creates a `StringName` on every call. Keep it in a static `StringName` field.

**Lists and LINQ**: `ToArray` and `Select` create new objects on every tick. Reuse an array where you can.

**Text of other controls**: A binding to a `LineEdit` or a `Button` reads the current text to compare it, which copies it from the engine. Show values that change on every tick in a label.

To find what allocates, record the game with `dotnet-trace` and group the allocations by method.

## Weather and shaders

A model can drive every shader of the world through global shader parameters. Bind the properties of a node, and write the parameters in their setters.

```csharp
public partial class Atmosphere : Node3D
{
    private static readonly StringName WetnessParameter = "wetness";
    private float _wetness;

    public override void _Ready() => RenderingServer.GlobalShaderParameterSet(WetnessParameter, _wetness);

    public float Wetness
    {
        get => _wetness;
        set
        {
            _wetness = value;
            RenderingServer.GlobalShaderParameterSet(WetnessParameter, value);
        }
    }
}
```

```ini
[node name="Atmosphere" parent="." instance=ExtResource("2")]
metadata/data_bind_Wetness = "Wetness"
```

Global shader parameters outlive the scene, and a binding doesn't write a value that the property already holds. Without the write in `_Ready`, a dry race after a rainy one would start on a wet road.

## Many entities

Bound item scenes suit hundreds of moving entities. For thousands, draw the list with MultiMesh instances. Each entity keeps its model, and a change rewrites a few values in one buffer instead of setting node properties. With 5,000 moving ants, the AntsWar demo spends 7 to 8 ms per tick with bound scenes and 1.4 ms with bound instances.

### MultiMesh instances

A `MultiMeshInstance3D` or `MultiMeshInstance2D` draws a list as instances of one mesh, without a node per item. Set `Instance` to a class that writes each item into its instance.

```ini
[node name="Ants" type="MultiMeshInstance3D" parent="."]
metadata/data_items = "Ants | Instance=AntInstance"
```

```csharp
public class AntInstance : IMultiMeshTemplate<Ant>
{
    public void Write(Ant ant, MultiMeshInstanceWriter instance)
    {
        instance.SetTransform(new Transform3D(Basis.Identity, new Vector3(ant.Position.X, 0, ant.Position.Y)));
        instance.SetCustomData(new Color(ant.Health, 0, 0, 0));
    }
}
```

An instance is written when its item is added, and again after the item raises `PropertyChanged`. The changed instances go to the engine together, once per frame. The order of the instances doesn't follow the list.

Give the MultiMesh its mesh and format in the scene or in a script. `SetColor` and `SetCustomData` require `use_colors` and `use_custom_data`, and a shader reads them as `COLOR` and `INSTANCE_CUSTOM`. The binding sets the instance count. If the scene is created more than once, turn on `resource_local_to_scene` for the MultiMesh.

With physics interpolation on, Godot blends each instance between the last two ticks, so the entities move smoothly at any frame rate while the binding writes them once per tick. Change the items during the physics tick, on the main thread. An added instance appears in place, and an instance that moves into the place of a removed one does not slide.

> [!NOTE]
> An item that jumps, such as on a respawn, slides to its new place over one tick. To place it without a slide, replace the item with itself in the list, such as `Ants[i] = Ants[i]`: the binding draws it as a new instance. Colors and custom data blend too, so a value that switches, such as a team color, changes over one tick.

> [!NOTE]
> Temporary engine limitation until [godot#126650](https://github.com/godotengine/godot/issues/126650) is fixed: if a game turns physics interpolation off for a `MultiMeshInstance3D` within a tick of a change, Godot overwrites the next changes with the last blended values, and the instances stay there until their items change again.

Godot culls a MultiMesh and picks its level of detail as a whole. For scenery that covers a large map, use one MultiMesh per area, so that the engine can skip the areas out of view.

### Several meshes

A `MultiMesh` draws one mesh. To draw a list of different kinds, such as deer and wolves, set `data_items` on a node with a `MultiMeshInstance3D` or `MultiMeshInstance2D` child per kind, and implement `IMultiMeshSelector<T>`. `Select` returns the name of the child that draws an item, or `null` to leave it out. After the item raises `PropertyChanged`, it moves to another child if the answer changed.

```ini
[node name="Animals" type="Node3D" parent="."]
metadata/data_items = "Animals | Instance=AnimalInstance"

[node name="Deer" type="MultiMeshInstance3D" parent="Animals"]

[node name="Wolf" type="MultiMeshInstance3D" parent="Animals"]
```

```csharp
public class AnimalInstance : IMultiMeshSelector<Animal>
{
    public string? Select(Animal animal) => animal.IsHidden ? null : animal.Kind.ToString();

    public void Write(Animal animal, MultiMeshInstanceWriter instance) =>
        instance.SetTransform(new Transform3D(Basis.Identity, animal.Position));
}
```

## Smooth motion

Turn on physics interpolation in the project settings to keep motion smooth above the tick rate. Godot then blends bound nodes and MultiMesh instances between the last two ticks.

**A world inside a page**: Godot turns interpolation off for controls and the nodes under them, so a 3D world inside a page moves in steps. Turn it back on for the root of the world.

```ini
[node name="World" type="Node3D" parent="."]
physics_interpolation_mode = 1
```

**Nodes moved on every frame**: A script that moves or draws nodes in `_Process` blends positions itself. Turn interpolation off for those nodes.

**Jumps**: When an entity jumps instead of moving, such as on a respawn, the model reports the jump, and the view calls `ResetPhysicsInterpolation` on its node.

On Linux, prefer the native Wayland driver. Under XWayland, the same game stalled for over 20 ms on 9% of its frames with vsync off, against 0.4% on Wayland. Set `display/display_server/driver.linuxbsd` to `wayland`: Godot falls back to X11 where Wayland is missing.

## Measurements

[CoastRacer](https://github.com/mysteryx93/HanumanInstitute.MvvmDialogs/tree/master/samples/Godot/CoastRacer#measurements): The same racing game with and without MVVM, compared on speed, garbage and code size.

[AntsWar](https://github.com/mysteryx93/HanumanInstitute.MvvmDialogs/tree/master/samples/Godot/AntsWar#measurements): Up to 20,000 ants, drawn through bound scenes, bound instances or directly.

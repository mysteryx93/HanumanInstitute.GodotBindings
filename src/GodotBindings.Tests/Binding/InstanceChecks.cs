using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HanumanInstitute.GodotBindings.Compiled;

namespace HanumanInstitute.GodotBindings.Tests;

/// <summary>Exercises lists drawn as MultiMesh instances, as a game draws thousands of units without a node for each.</summary>
public static class InstanceChecks
{
    public static async Task RunAsync(Control parent)
    {
        // The headless renderer keeps no MultiMesh buffer to read back.
        if (DisplayServer.GetName() == "headless")
        {
            GD.Print("SKIP MultiMesh instances: run the suite in a window to read the instances back");
            return;
        }
        CheckLayout(MultiMesh.TransformFormatEnum.Transform3D, true, true);
        CheckLayout(MultiMesh.TransformFormatEnum.Transform3D, false, false);
        CheckLayout(MultiMesh.TransformFormatEnum.Transform2D, true, true);
        CheckLayout(MultiMesh.TransformFormatEnum.Transform2D, false, true);

        var field = GD.Load<PackedScene>(GeneratedScenes.Fixtures.SquadMarkers.Path).Instantiate<Node3D>();
        parent.AddChild(field);
        var squad = new Squad();
        squad.Units.Add(new() { Name = "Ada", Place = new(1, 2) });
        squad.Units.Add(new() { Name = "Bea", Place = new(3, 4) });
        GeneratedScenes.Fixtures.SquadMarkers.Bind(field, squad);
        var mesh = field.GetNode<MultiMeshInstance3D>("Markers").Multimesh;
        await Frames(parent);
        Check(mesh.VisibleInstanceCount == 2 && mesh.InstanceCount >= 2, $"The list did not fill the instances: {mesh.VisibleInstanceCount} of {mesh.InstanceCount}.");
        Check(Origin(mesh, 0) == new Vector3(1, 0, 2) && Origin(mesh, 1) == new Vector3(3, 0, 4), "The template did not place the units.");
        Check(mesh.GetInstanceCustomData(1) == new Color(1, 3, 0, 0), "The template did not write custom data: " + mesh.GetInstanceCustomData(1));
        Check(mesh.GetInstanceColor(0) == Colors.White, "An instance the template does not color did not start white: " + mesh.GetInstanceColor(0));

        var ada = squad.Units[0];
        ada.Place = new(5, 6);
        ada.Notify(nameof(Unit.Place));
        ada.Alive = false;
        ada.Notify(nameof(Unit.Alive));
        await Frames(parent);
        Check(Origin(mesh, 0) == new Vector3(5, 0, 6) && mesh.GetInstanceCustomData(0).R == 0, "A changed unit did not rewrite its instance.");
        ada.Place = new(9, 9);
        await Task.Run(() => ada.Notify(nameof(Unit.Place)));
        await Frames(parent);
        Check(Origin(mesh, 0) == new Vector3(9, 0, 9), "A notification from a worker thread did not rewrite the instance.");
        // A burst of notifications from a worker writes the last value of each unit.
        var bea = squad.Units[1];
        await Task.Run(() =>
        {
            for (var i = 0; i <= 1000; i++)
            {
                ada.Place = new(i, 1);
                ada.Notify(nameof(Unit.Place));
                bea.Place = new(1, i);
                bea.Notify(nameof(Unit.Place));
            }
        });
        await Frames(parent);
        Check(Origin(mesh, 0) == new Vector3(1000, 0, 1) && Origin(mesh, 1) == new Vector3(1, 0, 1000), "A burst from a worker thread lost the last values.");
        bea.Place = new(3, 4);
        bea.Notify(nameof(Unit.Place));

        squad.Units.RemoveAt(0);
        await Frames(parent);
        Check(mesh.VisibleInstanceCount == 1 && Origin(mesh, 0) == new Vector3(3, 0, 4), "Removing a unit did not move the last instance into its place.");
        ada.Notify(nameof(Unit.Place));
        await Frames(parent);
        Check(Origin(mesh, 0) == new Vector3(3, 0, 4), "A removed unit still wrote its instance.");

        // After the move the list is Bea, Cy: removing the second item removes Cy, wherever its instance is.
        var cy = new Unit { Name = "Cy", Place = new(7, 8) };
        squad.Units.Insert(0, cy);
        squad.Units.Move(0, 1);
        await Frames(parent);
        Check(mesh.VisibleInstanceCount == 2 && Origins(mesh).Contains(new Vector3(7, 0, 8)), "An inserted unit was not drawn.");
        squad.Units.RemoveAt(1);
        await Frames(parent);
        Check(mesh.VisibleInstanceCount == 1 && Origin(mesh, 0) == new Vector3(3, 0, 4), "A move lost track of which unit a list position holds.");

        squad.Units.Clear();
        squad.Units.Add(new() { Name = "Dee", Place = new(2, 2) });
        await Frames(parent);
        Check(mesh.VisibleInstanceCount == 1 && Origin(mesh, 0) == new Vector3(2, 0, 2), "A reset did not redraw the list.");

        parent.RemoveChild(field);
        Check(mesh.InstanceCount == 0, "A detached world kept its instances.");
        squad.Units.Add(new() { Name = "Late" });
        await Frames(parent);
        Check(mesh.InstanceCount == 0, "A detached world followed its list.");
        field.Free();

        // A MultiMesh that arrives with instances shows an empty list as no instance.
        var empty = GD.Load<PackedScene>(GeneratedScenes.Fixtures.SquadMarkers.Path).Instantiate<Node3D>();
        var authored = empty.GetNode<MultiMeshInstance3D>("Markers").Multimesh;
        authored.InstanceCount = 3;
        parent.AddChild(empty);
        GeneratedScenes.Fixtures.SquadMarkers.Bind(empty, new Squad());
        await Frames(parent);
        Check(authored.InstanceCount == 0, "An empty list kept the instances the MultiMesh arrived with: " + authored.InstanceCount);
        empty.Free();
        GD.Print("PASS MultiMesh instances: engine layout, placement, default color, item and worker notifications, worker bursts, swap removal, move, reset, detach and an empty list");

        await CheckSelectorAsync(parent);
        await CheckInterpolationAsync(parent);
    }

    // With physics interpolation, a unit that moves on a tick blends from where it was, and a moved or added instance does not slide.
    private static async Task CheckInterpolationAsync(Control parent)
    {
        var tree = parent.GetTree();
        var ticks = Engine.PhysicsTicksPerSecond;
        tree.PhysicsInterpolation = true;
        Engine.PhysicsTicksPerSecond = 4;
        var field = GD.Load<PackedScene>(GeneratedScenes.Fixtures.SquadMarkers.Path).Instantiate<Node3D>();
        // The root takes its mode from the project setting, which the suite leaves off.
        field.PhysicsInterpolationMode = Node.PhysicsInterpolationModeEnum.On;
        parent.AddChild(field);
        try
        {
            var squad = new Squad();
            var ada = new Unit { Name = "Ada", Place = new(0, 0) };
            squad.Units.Add(ada);
            squad.Units.Add(new() { Name = "Bea", Place = new(5, 5) });
            GeneratedScenes.Fixtures.SquadMarkers.Bind(field, squad);
            var mesh = field.GetNode<MultiMeshInstance3D>("Markers").Multimesh;
            await Ticks(parent, 2);

            // A slow frame can span the whole tick and show no place between, so the unit moves again then. Without a blend, no move shows one.
            var paths = new List<string>();
            var blends = false;
            for (var i = 0; i < 9 && !(blends && ada.Place.X > 0); i++)
            {
                ada.Place = new(ada.Place.X > 0 ? 0 : 8, 0);
                ada.Notify(nameof(Unit.Place));
                var path = await SampleTickAsync(parent, () => Origin(mesh, 0).X);
                Check(Math.Abs(path[^1] - ada.Place.X) < .5f, "A moved unit did not reach its place: " + path[^1]);
                blends |= path.Any(x => x is > .5f and < 7.5f);
                paths.Add(string.Join(", ", path.Select(x => x.ToString("N1"))));
            }
            Check(blends, "A moved unit did not blend between ticks: " + string.Join("; ", paths));

            // Bea moves into Ada's instance, and Cy takes a new one; neither slides from where another unit was.
            squad.Units.Remove(ada);
            squad.Units.Add(new() { Name = "Cy", Place = new(-4, 0) });
            var places = await SampleTickAsync(parent, () => (Origin(mesh, 0), Origin(mesh, 1)));
            Check(places.All(x => x == (new Vector3(5, 0, 5), new Vector3(-4, 0, 0))),
                "A moved or added instance slid between ticks: " + string.Join(", ", places.Distinct()));

            // Bea jumps and is replaced with herself in the list: she appears in her new place, and Cy takes her instance without a slide.
            var bea = squad.Units[0];
            bea.Place = new(50, 5);
            squad.Units[0] = bea;
            var jumped = await SampleTickAsync(parent, () => (Origin(mesh, 0), Origin(mesh, 1)));
            Check(jumped.All(x => x == (new Vector3(-4, 0, 0), new Vector3(50, 0, 5))),
                "A unit replaced in the list slid to where it jumped: " + string.Join(", ", jumped.Distinct()));

            // Godot keeps interpolating a MultiMesh for a tick after its last change. The Vulkan renderers report each frame
            // that finds its buffer gone, so run the suite with --rendering-method forward_plus to cover this case.
            // This covers the workaround for https://github.com/godotengine/godot/issues/126648. Once it is fixed, the check still
            // applies with an instance count of 0, and the instance count condition can require 0.
            // A script creates the node, and the binding ends while the node stays, as when a game stops drawing a list.
            var markers = new MultiMeshInstance3D { PhysicsInterpolationMode = Node.PhysicsInterpolationModeEnum.On };
            parent.AddChild(markers);
            var errors = new EngineErrors();
            OS.AddLogger(errors);
            try
            {
                markers.Multimesh = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new BoxMesh() };
                var scope = BindingScope.ForEmbedded(markers);
                var units = new System.Collections.ObjectModel.ObservableCollection<Unit> { new() { Name = "Dee", Place = new(1, 1) } };
                scope.BindInstances<Unit>(markers, _ => units, new UnitMarker());
                // Like a game, the unit moves on every tick until the binding ends between two ticks.
                for (var i = 1; i <= 3; i++)
                {
                    await Ticks(parent, 1);
                    units[0].Place = new(i * 2, 0);
                    units[0].Notify(nameof(Unit.Place));
                }
                await Frames(parent);
                await Frames(parent);
                scope.Dispose();
                await Ticks(parent, 3);
                Check(markers.Multimesh.VisibleInstanceCount == 0 && markers.Multimesh.InstanceCount <= 1 && errors.Errors.Count == 0,
                    $"An ended binding left {markers.Multimesh.InstanceCount} instances or engine errors: " + string.Join("; ", errors.Errors.Distinct()));
            }
            finally
            {
                OS.RemoveLogger(errors);
                markers.Free();
            }
            GD.Print("PASS MultiMesh interpolation: a moved unit blends between ticks, a swapped, added or replaced instance does not slide, an ended binding stops");
        }
        finally
        {
            parent.RemoveChild(field);
            field.Free();
            tree.PhysicsInterpolation = false;
            Engine.PhysicsTicksPerSecond = ticks;
        }
    }

    // A selector draws each unit with the MultiMesh of its kind, and moves it when its kind changes.
    private static async Task CheckSelectorAsync(Control parent)
    {
        var field = GD.Load<PackedScene>(GeneratedScenes.Fixtures.SquadKinds.Path).Instantiate<Node3D>();
        parent.AddChild(field);
        var squad = new Squad();
        var ada = new Unit { Name = "Ada", Place = new(1, 1) };
        squad.Units.Add(ada);
        squad.Units.Add(new() { Name = "Bea", Place = new(2, 2) });
        squad.Units.Add(new() { Name = "Hidden", Place = new(3, 3) });
        GeneratedScenes.Fixtures.SquadKinds.Bind(field, squad);
        var alive = field.GetNode<MultiMeshInstance3D>("Kinds/Alive").Multimesh;
        var fallen = field.GetNode<MultiMeshInstance3D>("Kinds/Fallen").Multimesh;
        await Frames(parent);
        Check(alive.VisibleInstanceCount == 2 && Origins(alive).Contains(new Vector3(1, 0, 1)) && Origins(alive).Contains(new Vector3(2, 0, 2)),
            "The selector did not draw the living units with their MultiMesh.");
        Check(fallen.VisibleInstanceCount == 0, "A kind without units drew instances: " + fallen.VisibleInstanceCount);

        ada.Alive = false;
        ada.Notify(nameof(Unit.Alive));
        await Frames(parent);
        Check(alive.VisibleInstanceCount == 1 && Origin(alive, 0) == new Vector3(2, 0, 2), "A fallen unit stayed with the living.");
        Check(fallen.VisibleInstanceCount == 1 && Origin(fallen, 0) == new Vector3(1, 0, 1), "A fallen unit did not move to its MultiMesh.");

        squad.Units.Remove(ada);
        await Frames(parent);
        Check(fallen.VisibleInstanceCount == 0 && alive.VisibleInstanceCount == 1, "Removing a unit did not release its instance in its MultiMesh.");

        parent.RemoveChild(field);
        Check(alive.InstanceCount == 0 && fallen.InstanceCount == 0, "A detached world kept the instances of its kinds.");
        field.Free();
        GD.Print("PASS MultiMesh selector: one MultiMesh per kind, a left-out item, a change of kind, removal and detach");
    }

    // The engine writes one instance through its own API and the writer another: their values must match.
    // The engine keeps colors at half precision, so the colors are exact in half floats.
    private static void CheckLayout(MultiMesh.TransformFormatEnum format, bool colors, bool customData)
    {
        var mesh = new MultiMesh { TransformFormat = format, UseColors = colors, UseCustomData = customData, Mesh = new BoxMesh(), InstanceCount = 1 };
        var values = new float[MultiMeshInstanceWriter.GetStride(format, colors, customData)];
        var writer = new MultiMeshInstanceWriter(values, format, colors, customData);
        if (format == MultiMesh.TransformFormatEnum.Transform3D)
        {
            var transform = new Transform3D(new Basis(new Vector3(1, 2, 3), new Vector3(4, 5, 6), new Vector3(7, 8, 9)), new Vector3(10, 11, 12));
            mesh.SetInstanceTransform(0, transform);
            writer.SetTransform(transform);
        }
        else
        {
            var transform = new Transform2D(new Vector2(1, 2), new Vector2(3, 4), new Vector2(5, 6));
            mesh.SetInstanceTransform2D(0, transform);
            writer.SetTransform(transform);
        }
        if (colors)
        {
            mesh.SetInstanceColor(0, new Color(.25f, .5f, .75f, 1));
            writer.SetColor(new Color(.25f, .5f, .75f, 1));
        }
        if (customData)
        {
            mesh.SetInstanceCustomData(0, new Color(13, 14, 15, 16));
            writer.SetCustomData(new Color(13, 14, 15, 16));
        }
        var engine = mesh.Buffer;
        Check(engine.SequenceEqual(values),
            $"The writer's {format} layout with colors={colors} and custom data={customData} differs from the engine's: [{string.Join(", ", values)}] against [{string.Join(", ", engine)}].");
    }

    private static Vector3 Origin(MultiMesh mesh, int index) => mesh.GetInstanceTransform(index).Origin;

    private static Vector3[] Origins(MultiMesh mesh) =>
        Enumerable.Range(0, mesh.VisibleInstanceCount).Select(x => Origin(mesh, x)).ToArray();

    // Deferred work, such as sending instances to the engine, runs before the next frames.
    private static async Task Frames(Node node)
    {
        for (var i = 0; i < 2; i++)
        {
            await node.ToSignal(node.GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    // Waits for a number of physics ticks.
    private static async Task Ticks(Node node, int count)
    {
        for (var i = 0; i < count; i++)
        {
            await node.ToSignal(node.GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
    }

    // Reads a value on each drawn frame until the next physics tick is drawn. A read shows the frame drawn before it.
    private static async Task<List<TValue>> SampleTickAsync<TValue>(Node node, Func<TValue> read)
    {
        var values = new List<TValue>();
        var tick = Engine.GetPhysicsFrames();
        while (Engine.GetPhysicsFrames() <= tick + 1)
        {
            await node.ToSignal(node.GetTree(), SceneTree.SignalName.ProcessFrame);
            values.Add(read());
        }
        return values;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}

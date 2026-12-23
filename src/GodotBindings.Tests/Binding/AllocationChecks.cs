using System;
using Godot;

namespace HanumanInstitute.GodotBindings.Tests;

/// <summary>Measures the garbage of bindings that update on every tick, which causes collections during a game.</summary>
public static class AllocationChecks
{
    private const int Changes = 1000;

    public static void Run(Control parent)
    {
        var field = GD.Load<PackedScene>(GeneratedScenes.Fixtures.SquadField.Path).Instantiate<Node3D>();
        parent.AddChild(field);
        var bound = new Unit { Name = "Ada" };
        var squad = new Squad();
        squad.Units.Add(bound);
        GeneratedScenes.Fixtures.SquadField.Bind(field, squad);
        // The notification itself allocates its arguments, so a unit with a plain listener gives the baseline.
        var plain = new Unit { Name = "Bea" };
        plain.PropertyChanged += (_, _) => { };
        Move(bound);
        Move(plain);
        Rename(bound);
        Rename(plain);

        var extra = Move(bound) - Move(plain);
        var text = Rename(bound) - Rename(plain);

        var view = field.GetNode<Node3D>("Units").GetChild<UnitView>(0);
        Check(view.Position == new Vector3(Changes, 0, 0), "The measured binding did not move its unit: " + view.Position);
        Check(extra == 0, $"A bound update allocated {extra / (double)Changes} bytes.");
        Check(view.GetNode<Label3D>("Caption").Text == "Cy", "The measured binding did not rename its unit.");
        Check(text == 0, $"A bound label update allocated {text / (double)Changes} bytes.");
        field.Free();
        GD.Print("PASS bound updates of a node property and of a label allocate nothing");
    }

    // Moves the unit many times and returns the bytes allocated.
    private static long Move(Unit unit)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var step = 1; step <= Changes; step++)
        {
            unit.Place = new(step, 0);
            unit.Notify(nameof(Unit.Place));
        }
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    // Renames the unit many times and returns the bytes allocated.
    private static long Rename(Unit unit)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var step = 1; step <= Changes; step++)
        {
            unit.Name = step % 2 == 0 ? "Cy" : "Di";
            unit.Notify(nameof(Unit.Name));
        }
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}

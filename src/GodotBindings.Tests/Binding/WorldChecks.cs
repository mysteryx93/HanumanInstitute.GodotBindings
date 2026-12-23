using System;
using System.Linq;
using Godot;

namespace HanumanInstitute.GodotBindings.Tests;

/// <summary>Exercises bound item scenes with 3D roots under a plain 3D node, as a game world spawns units.</summary>
public static class WorldChecks
{
    public static void Run(Control parent)
    {
        var field = GD.Load<PackedScene>(GeneratedScenes.Fixtures.SquadField.Path).Instantiate<Node3D>();
        parent.AddChild(field);
        var squad = new Squad();
        squad.Units.Add(new() { Name = "Ada", Place = new(1, 2) });
        squad.Units.Add(new() { Name = "Bea", Place = new(3, 4) });
        GeneratedScenes.Fixtures.SquadField.Bind(field, squad);
        var units = field.GetNode<Node3D>("Units");

        Check(Names(units) == "Ada,Bea", "Item scenes were not added in list order: " + Names(units));
        var ada = units.GetChild<UnitView>(0);
        Check(ada.Position == new Vector3(1, 0, 2), "The converter did not place the unit: " + ada.Position);
        squad.Units[0].Place = new(5, 6);
        squad.Units[0].Notify(nameof(Unit.Place));
        Check(ada.Position == new Vector3(5, 0, 6), "A moved unit did not follow its model: " + ada.Position);
        squad.Units[0].Alive = false;
        squad.Units[0].Notify(nameof(Unit.Alive));
        Check(!ada.Visible, "A dead unit stayed visible.");
        squad.Units[0].Strike(7);
        Check(ada.Hits.SequenceEqual([7]), "The script of a 3D item scene did not receive its unit's event.");

        squad.Units.Insert(0, new() { Name = "Cy" });
        squad.Units.Move(2, 0);
        Check(Names(units) == "Bea,Cy,Ada", "Insertion and move did not reorder the item scenes: " + Names(units));
        Check(ReferenceEquals(units.GetChild(2), ada), "A move recreated the scene of an existing unit.");
        squad.Units.RemoveAt(0);
        Check(Names(units) == "Cy,Ada", "A removed unit kept its scene: " + Names(units));
        Check(field.GetNode("Ground").GetIndex() == 0, "The item binding disturbed a sibling of its parent.");

        parent.RemoveChild(field);
        Check(units.GetChildCount() == 0, "A detached world kept its item scenes.");
        squad.Units.Add(new() { Name = "Late" });
        Check(units.GetChildCount() == 0, "A detached world followed its list.");
        field.Free();
        GD.Print("PASS 3D item scenes under a plain node: placement through a converter, visibility, script events, insert, move, remove and detach");
    }

    private static string Names(Node units) =>
        string.Join(",", units.GetChildren().Select(x => x.GetNode<Label3D>("Caption").Text));

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}

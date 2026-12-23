using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;

namespace HanumanInstitute.GodotBindings.Tests;

// A game unit placed on the ground plane by the model.
public class Unit : INotifyPropertyChanged
{
    public string Name { get; set; } = "";
    public System.Numerics.Vector2 Place { get; set; }
    public bool Alive { get; set; } = true;
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action<int>? Hit;
    public void Notify(string property) => PropertyChanged?.Invoke(this, new(property));
    public void Strike(int damage) => Hit?.Invoke(damage);
}

// A collection of units shown in a 3D world.
public class Squad
{
    public ObservableCollection<Unit> Units { get; } = [];
}

// Lifts a ground position into the 3D world.
public class PlaceConverter : IBindingConverter<System.Numerics.Vector2, global::Godot.Vector3>
{
    public global::Godot.Vector3 Convert(System.Numerics.Vector2 value, CultureInfo culture) => new(value.X, 0, value.Y);
}

// Draws a unit as a MultiMesh instance at its place, with its life and name length as custom data. It leaves the color alone.
public class UnitMarker : IMultiMeshTemplate<Unit>
{
    public void Write(Unit item, MultiMeshInstanceWriter instance)
    {
        instance.SetTransform(new global::Godot.Transform3D(global::Godot.Basis.Identity, new(item.Place.X, 0, item.Place.Y)));
        instance.SetCustomData(new(item.Alive ? 1 : 0, item.Name.Length, 0, 0));
    }
}

// Draws living units with one MultiMesh and fallen ones with another, and leaves out a unit named Hidden.
public class UnitKinds : IMultiMeshSelector<Unit>
{
    public string? Select(Unit item) => item.Name == "Hidden" ? null : item.Alive ? "Alive" : "Fallen";

    public void Write(Unit item, MultiMeshInstanceWriter instance) =>
        instance.SetTransform(new global::Godot.Transform3D(global::Godot.Basis.Identity, new(item.Place.X, 0, item.Place.Y)));
}

using Godot;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>The row of a ware, which receives an object of its list.</summary>
public partial class WareRow : Label, ISceneItemContext<Guild>
{
    /// <summary>Gets the object, and whether it arrived before the row entered the tree.</summary>
    public (Guild? Guild, bool WasOutside) Context { get; private set; }

    public void BindContext(Guild context) => Context = (context, !IsInsideTree());
}

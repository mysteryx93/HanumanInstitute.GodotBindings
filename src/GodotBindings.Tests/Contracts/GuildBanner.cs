using Godot;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>A control whose own properties tell whether they accept a null.</summary>
public partial class GuildBanner : Control
{
    public int? Members { get; set; } = 5;

    public Guild Guild { get; set; } = new() { Name = "Written in the scene" };
}

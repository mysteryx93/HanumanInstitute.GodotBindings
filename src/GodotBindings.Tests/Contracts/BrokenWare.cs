using System;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>A ware whose name can't be read for a while.</summary>
public class BrokenWare : Ware
{
    public bool Fails { get; set; } = true;
    public override string Name => Fails ? throw new InvalidOperationException("The label is torn.") : "Rope";
}

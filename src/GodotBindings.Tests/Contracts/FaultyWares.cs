using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>A list whose second ware can't be read for a while.</summary>
public class FaultyWares : ObservableCollection<Ware>, IReadOnlyList<Ware>
{
    public bool Fails { get; set; } = true;
    Ware IReadOnlyList<Ware>.this[int index] => Fails && index == 1 ? throw new InvalidOperationException("The shelf is stuck.") : Items[index];
}

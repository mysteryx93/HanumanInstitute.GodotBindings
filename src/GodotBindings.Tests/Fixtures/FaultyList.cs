using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace HanumanInstitute.GodotBindings.Tests;

// An observable list whose items can't be read for a while.
public class FaultyList : ObservableCollection<Choice>, IReadOnlyList<Choice>
{
    public bool Fails { get; set; }
    Choice IReadOnlyList<Choice>.this[int index] => Fails ? throw new InvalidOperationException("The list is unreadable.") : Items[index];
}

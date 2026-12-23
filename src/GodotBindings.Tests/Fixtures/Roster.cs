using System;
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace HanumanInstitute.GodotBindings.Tests;

// A list of members of several kinds, each kind displayed by its own scene.
public class Roster : INotifyPropertyChanged
{
    public string Title { get; set; } = "Guild";
    public ObservableCollection<Member> Members { get; } = [new Knight { Name = "Ada" }, new Mage { Name = "Bea" }];
    public Member? Leader { get; set; }
    public int Level { get; set; } = 7;
    public bool Locked { get; set; }
    public bool Ready { get; set; } = true;
    public int Joined { get; private set; }

    // A button joins while the roster is ready.
    public void Join() => Joined++;

    [DependsOn(nameof(Ready))]
    public bool CanJoin(object? parameter) => Ready;

    public int Broken => Level < 0 ? throw new InvalidOperationException("The level is negative.") : Level;

    public event PropertyChangedEventHandler? PropertyChanged;
    public void Notify(string property) => PropertyChanged?.Invoke(this, new(property));
}

public class Member
{
    public string Name { get; set; } = "";
    public double Health { get; set; } = 80;
}

public class Knight : Member;

public class Mage : Member;

using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;

namespace HanumanInstitute.GodotBindings.Tests;

public enum Rank { Novice = 1, Master }

// A model whose members can fail, with a menu and pages.
public class Desk : INotifyPropertyChanged, ICommand
{
    public bool Fails { get; set; }
    public bool Refuses { get; set; }
    public ICommand Act => Fails ? throw new InvalidOperationException("The desk is closed.") : this;
    public int Runs { get; private set; }
    public object? Received { get; private set; }
    public int TabRuns { get; private set; }
    public void CountTab(long tab) => TabRuns++;
    public ObservableCollection<Choice> Pages { get; } = [new() { Name = "A" }, new() { Name = "B" }, new() { Name = "C" }];
    public int Writes { get; private set; }
    public Choice? Page
    {
        get;
        set
        {
            field = value;
            Writes++;
            Notify(nameof(Page));
        }
    }
    public Rank Rank { get; set; } = Rank.Master;
    public float Heat { get; set; } = .5f;
    public int?[] Sizes { get; } = [1, null, 3];
    public long? Size { get; set; } = 3;

    public bool CanExecute(object? parameter) =>
        Refuses ? throw new InvalidOperationException("The desk cannot tell.") : parameter is not Choice { Name: "B" };
    public void Execute(object? parameter)
    {
        Runs++;
        Received = parameter;
    }
    public event EventHandler? CanExecuteChanged;
    public void AskAgain() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    public event PropertyChangedEventHandler? PropertyChanged;
    public void Notify(string property) => PropertyChanged?.Invoke(this, new(property));
}

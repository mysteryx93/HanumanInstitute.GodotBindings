using System.Collections.ObjectModel;
using System.ComponentModel;
using Godot;

namespace HanumanInstitute.GodotBindings.Tests;

// Lists that drop-downs display, with their selection.
public class Settings : INotifyPropertyChanged
{
    public SelectionList<Choice> Choices { get; } = new([new() { Name = "One" }, new() { Name = "Two" }]);
    public SelectionList<Choice> Documents { get; } = new([new() { Name = "A" }, new() { Name = "B" }, new() { Name = "C" }]);
    public ObservableCollection<DifficultyMode> Modes { get; set; } = [];
    public Difficulty[] Difficulties { get; set; } = [Difficulty.Easy, Difficulty.Normal, Difficulty.Hard];

    // The game refuses the hardest setting.
    public Difficulty Difficulty
    {
        get;
        set
        {
            field = value == Difficulty.Hard ? field : value;
            Notify(nameof(Difficulty));
        }
    } = Difficulty.Normal;

    public Difficulty? Mode { get; set; }
    public int Page { get; set; }
    public bool Collapsed { get; set; }
    public Color Tint { get; set; }
    public int Saves { get; private set; }
    public bool IsDirty { get; set; }

    // A button runs the method, enabled while CanSave allows it.
    public void Save() => Saves++;

    [DependsOn(nameof(IsDirty))]
    public bool CanSave(object? parameter) => IsDirty;

    public event PropertyChangedEventHandler? PropertyChanged;
    public void Notify(string property) => PropertyChanged?.Invoke(this, new(property));
}

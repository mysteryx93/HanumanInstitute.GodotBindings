using System.ComponentModel;

namespace HanumanInstitute.GodotBindings.Tests;

public enum Difficulty
{
    Easy,
    Normal,
    Hard
}

// Values whose types differ from those of the controls that show them.
public class Stats : INotifyPropertyChanged
{
    public int Level { get; set; } = 3;
    public float Speed { get; set; } = 1.5f;
    public bool Muted { get; set; } = true;
    public Difficulty Difficulty { get; set; } = Difficulty.Normal;
    public Stats? Rival { get; set; }
    public event PropertyChangedEventHandler? PropertyChanged;
    public void Notify(string property) => PropertyChanged?.Invoke(this, new(property));
}

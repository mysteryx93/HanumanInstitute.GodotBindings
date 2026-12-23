using System.ComponentModel;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

public class Guild : INotifyPropertyChanged
{
    public string? Name { get; set { field = value; PropertyChanged?.Invoke(this, new(nameof(Name))); } }
    public int Size { get; set; } = 12;
    public int Fee { get; set; }
    public Godot.Texture2D? Flag { get; set; }
    public event PropertyChangedEventHandler? PropertyChanged;
}

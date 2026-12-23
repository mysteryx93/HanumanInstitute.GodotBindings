using System.ComponentModel;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

public class Ware : INotifyPropertyChanged
{
    public virtual string Name { get; init; } = "";
    public string? Hint { get; set { field = value; PropertyChanged?.Invoke(this, new(nameof(Hint))); } }
    public bool IsSold { get; set { field = value; PropertyChanged?.Invoke(this, new(nameof(IsSold))); } }
    public event PropertyChangedEventHandler? PropertyChanged;
}

using System;
using System.ComponentModel;
using System.Windows.Input;

namespace HanumanInstitute.GodotBindings.Tests;

public class Choice : INotifyPropertyChanged, ICommand
{
    public string Name { get; set; } = "Initial";
    public double Amount { get; set; } = 150;
    public Choice? Detail { get; set; }
    public Choice[] Rows { get; init; } = [];
    public ICommand Edit => this;
    public int Edits { get; private set; }
    public double Accepted
    {
        get;
        set
        {
            if (value < 2 || field == Math.Round(value))
            {
                return;
            }
            field = Math.Round(value);
            Notify(nameof(Accepted));
        }
    } = 5;
    public string TrimmedName
    {
        get;
        set
        {
            field = value.Trim();
            Notify(nameof(TrimmedName));
        }
    } = "";
    bool ICommand.CanExecute(object? parameter) => true;
    void ICommand.Execute(object? parameter) => Edits++;
    event EventHandler? ICommand.CanExecuteChanged { add { } remove { } }
    public double Minimum { get; set; }
    public double Maximum { get; set; } = 200;
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action<int>? Presented;
    public void Notify(string property) => PropertyChanged?.Invoke(this, new(property));
    public void Present(int value) => Presented?.Invoke(value);
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using Godot;

namespace HanumanInstitute.GodotBindings.Tests;

// Values shown in several languages and cultures, with lists, indexes and validation errors.
public class Ledger : INotifyPropertyChanged, INotifyDataErrorInfo
{
    public int Coins
    {
        get
        {
            CoinReads++;
            return field;
        }
        set;
    } = 1;

    public int CoinReads { get; private set; }
    public long Hoard { get; set; } = 3_000_000_002;
    public double Price { get; set; } = 1234.5;
    public Color Tint { get; set; } = Colors.Red;
    public Scores Scores { get; } = new();
    public ObservableCollection<Choice> Choices { get; } = [new() { Name = "One" }, new() { Name = "Two" }, new() { Name = "Three" }];
    public ObservableCollection<Choice> Picked { get; } = [];
    public Choice? Selected
    {
        get;
        set
        {
            field = value;
            Notify(nameof(Selected));
        }
    }

    public string Name
    {
        get;
        set
        {
            field = value;
            Notify(nameof(Name));
            ErrorsChanged?.Invoke(this, new(nameof(Name)));
        }
    } = "Ada";

    public bool HasErrors => Name.Length == 0;
    public IEnumerable GetErrors(string? propertyName) =>
        propertyName == nameof(Name) && HasErrors ? new[] { "Enter a name.", "A name shows on the board." } : Array.Empty<string>();

    public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged;
    public event PropertyChangedEventHandler? PropertyChanged;
    public void Notify(string property) => PropertyChanged?.Invoke(this, new(property));
}

// A table that reports changes of its values as the indexer, like a dictionary that notifies.
public class Scores : INotifyPropertyChanged
{
    private readonly Dictionary<string, double> _values = new() { ["Hard"] = 3 };

    public double this[string key]
    {
        get => _values.TryGetValue(key, out var value) ? value : 0;
        set
        {
            _values[key] = value;
            PropertyChanged?.Invoke(this, new("Item[]"));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

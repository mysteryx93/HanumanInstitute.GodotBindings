using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace HanumanInstitute.GodotBindings.Tests.Contracts;

/// <summary>The model of the contracts: a shop, as in the documentation.</summary>
public class Shop : INotifyPropertyChanged
{
    public string Name { get; set { field = value; Writes++; Notify(); } } = "Mira";
    public int Writes { get; private set; }
    public int Coins { get; set { field = value; Notify(); } } = 3;
    public int Slots { get; set { field = value; SlotWrites++; Notify(); } }
    public int SlotWrites { get; private set; }
    public float Health { get; set { field = value; Notify(); } } = .5f;
    public string? Motto { get; set { field = value; Notify(); } }
    public DateTime Since { get; set { field = value; Notify(); } } = new(2026, 12, 22);
    public Difficulty Difficulty { get; set { field = value; Notify(); } } = Difficulty.Normal;
    public Guild? Guild { get; set { field = value; Notify(); } }
    public Potion? Potion { get; set { field = value; Notify(); } }
    public ObservableCollection<Ware> Wares { get; set { field = value; Notify(); } } = [new() { Name = "Sword", Hint = "Sharp" }, new() { Name = "Shield", Hint = "Heavy", IsSold = true }];
    public Ware? Ware { get; set { field = value; Notify(); } }
    public Dictionary<string, int> Stock { get; } = new() { ["Rope"] = 4 };
    public bool IsBroken => Coins < 100 ? true : throw new InvalidOperationException("The shop is too rich.");
    public ObservableCollection<object> Shelf { get; } = [new()];
    public double Rent { get; set { field = value <= 50 ? value : throw new InvalidOperationException("The rent is too high."); Notify(); } } = 10;
    public int Defeats { get; private set; }
    public int Stars { get; private set; }
    public int Payments { get; private set; }
    public void Pay(int coins) => (Payments, Coins) = (Payments + 1, Coins - coins);
    public List<Ware> Sales { get; } = [];
    public void Defeat() => Defeats++;
    public void Rate(int stars) => Stars = stars;
    public void Sell(Ware ware) => Sales.Add(ware);
    public bool CanSell(object? ware) => ware is not Ware { Name: "Relic" };
    public void Restock() => Coins += 10;

    [DependsOn(nameof(Coins))]
    public bool CanRestock(object? parameter) => Coins < 10;

    public event PropertyChangedEventHandler? PropertyChanged;
    public void Announce(string property) => Notify(property);
    private void Notify([CallerMemberName] string property = "") => PropertyChanged?.Invoke(this, new(property));
}

namespace HanumanInstitute.GodotBindings.Generators.Tests;

/// <summary>
/// A game whose main scene, Shop.tscn, displays Shop. A case adds the nodes that it checks.
/// </summary>
public static class ShopGame
{
    /// <summary>
    /// The first line of the nodes that a case adds to the scene, counted from 1.
    /// </summary>
    public const int FirstLine = 6;

    private const string Source = """
        #nullable enable
        using System;
        using System.Collections.Generic;
        using System.Collections.ObjectModel;
        using System.Globalization;
        using System.Windows.Input;
        using Godot;
        using HanumanInstitute.GodotBindings;
        namespace Game
        {
            public enum Stat { Strength, Luck }
            public enum NumeralCase { Upper, Lower }
            public class Item { public string Name { get; set; } = ""; public string? Hint { get; set; } public bool IsSold { get; set; } public int Price { get; set; } public Texture2D? Icon { get; set; } }
            public class Weapon : Item { }
            public class Guild { public string? Name { get; set; } public int Size { get; set; } public Texture2D? Flag { get; set; } }
            public partial class PotionData : Resource { public int Price { get; set; } public string Label { get; set; } = ""; }
            public class Shop
            {
                public string Name { get; set; } = "";
                public string? Motto { get; set; }
                public int Coins { get; set; }
                public int Level { get; set; }
                public double Ratio { get; set; }
                public decimal Tax { get; set; }
                public bool IsOpen { get; set; }
                public Color Tint { get; set; }
                public Texture2D? Icon { get; set; }
                public DateTime Since { get; set; }
                public Stat Stat { get; set; }
                public Guild? Guild { get; set; }
                public Item? Current { get; set; }
                public Weapon? Weapon { get; set; }
                public PotionData Potion { get; } = new();
                public ObservableCollection<Item> Items { get; } = [];
                public ObservableCollection<string> Lines { get; } = [];
                public Dictionary<Stat, int> Stats { get; } = [];
                public Dictionary<int, string> Floors { get; } = [];
                public Dictionary<string, int> Scores { get; } = [];
                public ICommand Buy => null!;
                public void Close() { }
                public void Rate(int stars) { }
            }
            public class RomanConverter(NumeralCase letters) : IBindingConverter<int, string>
            {
                public string Convert(int value, CultureInfo culture) => letters.ToString();
            }
            public class ScaleConverter(double factor) : ITwoWayBindingConverter<int, double>
            {
                public double Convert(int value, CultureInfo culture) => value * factor;
                public int ConvertBack(double value, CultureInfo culture) => (int)(value / factor);
            }
            public class PriceConverter : IBindingConverter<int, double> { public double Convert(int value, CultureInfo culture) => value; }
            public class ItemTextConverter : IBindingConverter<Item?, string> { public string Convert(Item? value, CultureInfo culture) => value?.Name ?? ""; }
            public class ServiceConverter(Item item, int count) : IBindingConverter<int, string> { public string Convert(int value, CultureInfo culture) => item.Name + count; }
            public class EraDate(DateTime date) : IFormattable { public string ToString(string? format, IFormatProvider? provider) => date.ToString(format); }
            public class EraConverter : IBindingConverter<DateTime, EraDate> { public EraDate Convert(DateTime value, CultureInfo culture) => new(value); }
            public class LedgerConverter : IBindingConverter<(int Coins, DateTime Since), (int, EraDate)>
            {
                public (int, EraDate) Convert((int Coins, DateTime Since) value, CultureInfo culture) => (value.Coins, new(value.Since));
            }
            public class EraCulture : CultureInfo { public EraCulture() : base("ja-JP") { } }
            public partial class Gauge : Control
            {
                public float Glow { get; set; }
                public event Action? Emptied;
                public void Empty() => Emptied?.Invoke();
            }
        }
        """;

    /// <summary>
    /// Builds the game with nodes in its main scene.
    /// </summary>
    public static GodotConsumer Build(string nodes, string rootMetadata = "") => new GodotConsumer("Game", Source).WithFile("Shop.tscn", $"""
        [gd_scene format=3]
        [ext_resource type="Script" path="res://gauge.gd" id="gd"]
        [node name="Shop" type="Control"]
        metadata/data_type = "Shop"
        {(rootMetadata.Length == 0 ? "; no other metadata" : rootMetadata)}
        {nodes}
        """);

    /// <summary>
    /// Builds the game with one node that has one line of metadata, on the second line of the nodes.
    /// </summary>
    public static GodotConsumer BuildNode(string type, string metadata) => Build($"""
        [node name="Field" type="{type}" parent="."]
        metadata/data_{metadata}
        """);

    /// <summary>
    /// Checks that a node compiles, or that the build gives one error that tells the reason.
    /// </summary>
    public static void Check(string type, string metadata, string? reason) => Check(BuildNode(type, metadata), reason);

    /// <summary>
    /// Checks that a game compiles, or that the build gives one error that tells the reason.
    /// </summary>
    public static void Check(GodotConsumer game, string? reason)
    {
        if (reason == null)
        {
            Assert.Empty(game.Errors);
        }
        else
        {
            Assert.Contains(reason, Assert.Single(game.Errors), System.StringComparison.Ordinal);
        }
    }
}

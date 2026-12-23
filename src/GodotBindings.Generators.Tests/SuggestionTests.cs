using System.Text.Json;

namespace HanumanInstitute.GodotBindings.Generators.Tests;

// The names that the build leaves for the suggestions of docs/editor.md.
public class SuggestionTests
{
    [Fact]
    public void Build_ListsScenesWithTheMembersOfTheirModel()
    {
        var names = Read(ShopGame.BuildNode("Label", "bind = \"Name\""));

        Assert.Equal("Game.Shop", names.GetProperty("scenes").GetProperty("res://Shop.tscn").GetString());
        var shop = Properties(names, "Game.Shop");
        Assert.Equal("int", shop.GetProperty("Coins").GetProperty("type").GetString());
        Assert.Equal("Game.Guild", shop.GetProperty("Guild").GetProperty("model").GetString());
        Assert.Equal("Game.Item", shop.GetProperty("Items").GetProperty("item").GetString());
        Assert.Equal("int", Properties(names, "Game.Item").GetProperty("Price").GetProperty("type").GetString());
        Assert.Equal(["Buy", "Close", "Rate"], Commands(names, "Game.Shop"));
    }

    [Fact]
    public void Build_LeavesOutTypesOfDotNetAndGodot()
    {
        var names = Read(ShopGame.BuildNode("Label", "bind = \"Name\""));

        Assert.All(names.GetProperty("types").EnumerateObject(), x => Assert.StartsWith("Game.", x.Name));
        var icon = Properties(names, "Game.Shop").GetProperty("Icon");
        Assert.Equal("Texture2D", icon.GetProperty("type").GetString());
        Assert.False(icon.TryGetProperty("model", out _));
    }

    // Generators don't see each other's output, so the names come from the attributes.
    [Fact]
    public void Build_NamesWhatAToolkitGenerates()
    {
        var names = Read(Game("""
            public class ObservablePropertyAttribute : System.Attribute { }
            public class RelayCommandAttribute : System.Attribute { }
            public partial class Main
            {
                [ObservableProperty] private int _coins;
                [RelayCommand] private void Save() { }
                [RelayCommand] private System.Threading.Tasks.Task LoadAsync() => null!;
            }
            """));

        Assert.Equal("int", Properties(names, "Game.Main").GetProperty("Coins").GetProperty("type").GetString());
        Assert.Equal(["LoadCommand", "SaveCommand"], Commands(names, "Game.Main"));
    }

    [Fact]
    public void Build_ListsModelsThatNoSceneDisplays()
    {
        var names = Read(Game("""
            public class Main { public Main? Parent { get; set; } }
            public class Quest : System.ComponentModel.INotifyPropertyChanged { public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged; }
            public class Sword : System.ComponentModel.INotifyPropertyChanged
            {
                public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
            }
            public class Helper { }
            """));

        Assert.Equal(["Game.Main", "Game.Quest", "Game.Sword"],
            names.GetProperty("types").EnumerateObject().Select(x => x.Name).Order());
    }

    [Fact]
    public void Build_ListsModelsOfTheProjectsOfTheGame()
    {
        var models = new GodotConsumer("Game.Models", "namespace Game.Models { public class Quest : System.ComponentModel.INotifyPropertyChanged { public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged; public int Level { get; set; } } }", "Models", "Game.Models");
        var other = new GodotConsumer("Toolkit", "namespace Toolkit { public class Window { } }", "Toolkit", "Toolkit");

        var names = Read(new GodotConsumer("Game", "namespace Game { public class Main { } }", "", "Game.Client", models, other).WithScene("MainView.tscn", "metadata/data_type = \"Main\""));

        Assert.Equal(["Game.Main", "Game.Models.Quest"], names.GetProperty("types").EnumerateObject().Select(x => x.Name).Order());
    }

    [Theory]
    [InlineData("bind = \"Coin\"")]
    [InlineData("bind = \"Coins | Typo=1\"")]
    public void Build_WithAWrongBinding_StillListsTheScene(string metadata)
    {
        var game = ShopGame.BuildNode("Label", metadata);

        Assert.NotEmpty(game.Errors);
        Assert.True(Read(game).GetProperty("scenes").TryGetProperty("res://Shop.tscn", out _));
    }

    [Fact]
    public void Names_AddNothingToTheGame()
    {
        var tree = Assert.Single(ShopGame.BuildNode("Label", "bind = \"Name\"").Generated("Suggestions.g.cs"));

        Assert.Empty(tree.GetCompilationUnitRoot(TestContext.Current.CancellationToken).Members);
    }

    private static GodotConsumer Game(string types) => new GodotConsumer("Game", $$"""
        #nullable enable
        namespace Game { {{types}} }
        """).WithScene("MainView.tscn", "metadata/data_type = \"Main\"");

    // The second line holds the names, as JSON in a comment.
    private static JsonElement Read(GodotConsumer game)
    {
        var tree = Assert.Single(game.Generated("Suggestions.g.cs"));
        var line = tree.GetText(TestContext.Current.CancellationToken).Lines[1].ToString();
        Assert.StartsWith("// {", line);
        return JsonDocument.Parse(line.Substring(3)).RootElement;
    }

    private static JsonElement Properties(JsonElement names, string type) => names.GetProperty("types").GetProperty(type).GetProperty("properties");

    private static string[] Commands(JsonElement names, string type) =>
        names.GetProperty("types").GetProperty(type).GetProperty("commands").EnumerateArray().Select(x => x.GetString()!).Order().ToArray();
}

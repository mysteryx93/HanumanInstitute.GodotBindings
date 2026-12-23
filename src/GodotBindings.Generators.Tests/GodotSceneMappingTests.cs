using System;

namespace HanumanInstitute.GodotBindings.Generators.Tests;

public class GodotSceneMappingTests
{
    [Fact]
    public void Scene_DeclaresModel_DisplaysIt()
    {
        var game = new GodotConsumer("Game", "namespace Game.Menus { public class Settings { } }")
            .WithScene("Panels/Options.tscn", "metadata/data_type = \"Settings\"");

        Assert.Equal("res://Panels/Options.tscn", game.FindScene("Game.Menus.Settings"));
    }

    // The name of a scene has no meaning, even when it looks like that of a type.
    [Theory]
    [InlineData("", false)]
    [InlineData("metadata/data_context = \"\"", true)]
    public void Scene_WithoutModel_IsAnErrorOnlyWithBindings(string metadata, bool fails)
    {
        var game = new GodotConsumer("Game", "namespace Game { public class Level { } }").WithScene("Level.tscn", metadata);

        Assert.Equal(fails, game.Errors.Any(x => x.Contains("data_type")));
        Assert.Equal(fails ? 1 : 0, game.Errors.Length);
    }

    [Theory]
    [InlineData("", "res://Enemy.tscn")]
    [InlineData("metadata/data_type = \"Boss\"", "res://Boss.tscn")]
    public void InheritedScene_IsFoundOnlyForTheModelItDeclares(string metadata, string scene)
    {
        var game = new GodotConsumer("Game", "namespace Game { public class Enemy { } public class Boss : Enemy { } }")
            .WithScene("Enemy.tscn", "metadata/data_type = \"Enemy\"")
            .WithFile("Boss.tscn", $"""
                [gd_scene format=3]
                [ext_resource type="PackedScene" path="res://Enemy.tscn" id="1"]
                [node name="Root" instance=ExtResource("1")]
                {metadata}
                """);

        Assert.Equal(scene, game.FindScene("Game.Boss"));
        Assert.Equal("res://Enemy.tscn", game.FindScene("Game.Enemy"));
    }

    [Theory]
    [InlineData("Small", "res://Small.tscn")]
    [InlineData("Small Large", "res://Large.tscn")]
    [InlineData("Small Large Small", "res://Small.tscn")]
    [InlineData("Small Other", "res://Small.tscn")]
    [InlineData("Other", null)]
    [InlineData("", null)]
    public void Scenes_DeclareSameModel_UseTheLastDefaultAmongThem(string defaults, string? scene)
    {
        var calls = string.Concat(defaults.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => $"HanumanInstitute.GodotBindings.SceneRegistry.SetDefault(typeof(Item), \"res://{x}.tscn\");"));
        var game = new GodotConsumer("Game", $$"""
            namespace Game
            {
                public class Item { }
                public class Other { }
                public static class Setup
                {
                    [System.Runtime.CompilerServices.ModuleInitializer]
                    public static void Run() { {{calls}} }
                }
            }
            """)
            .WithScene("Large.tscn", "metadata/data_type = \"Item\"")
            .WithScene("Small.tscn", "metadata/data_type = \"Item\"")
            .WithScene("Other.tscn", "metadata/data_type = \"Other\"");

        if (scene != null)
        {
            Assert.Equal(scene, game.FindScene("Game.Item"));
            return;
        }
        Action act = () => game.FindScene("Game.Item");
        Assert.Contains("Several scenes display Game.Item", Assert.Throws<InvalidOperationException>(act).Message);
    }

    // Lists find the scene of a class or of its base classes, so one that declares an interface needs its path.
    [Theory]
    [InlineData("data_items = \"Items\"", "", true)]
    [InlineData("data_items = \"Contracts\"", "", true)]
    [InlineData("data_content = \"Item\"", "", true)]
    [InlineData("data_items = \"Items | res://ItemView.tscn\"", "", false)]
    [InlineData("data_items = \"Items\"", "Base", false)]
    [InlineData("data_items = \"Others\"", "", false)]
    public void ItemsWithoutScene_OnlyAnInterfaceSceneFits_Warns(string metadata, string other, bool warns)
    {
        var game = new GodotConsumer("Game", """
            namespace Game
            {
                public interface IItem { }
                public class Base { }
                public class Item : Base, IItem { }
                public class Other { }
                public class Bag
                {
                    public System.Collections.Generic.List<Item> Items { get; } = new();
                    public System.Collections.Generic.List<IItem> Contracts { get; } = new();
                    public System.Collections.Generic.List<Other> Others { get; } = new();
                    public Item Item { get; } = new();
                }
            }
            """)
            .WithScene("ItemView.tscn", "metadata/data_type = \"IItem\"")
            .WithScene("BagView.tscn", "metadata/data_type = \"Bag\"\nmetadata/" + metadata);
        if (other.Length > 0)
        {
            game.WithScene("OtherView.tscn", $"metadata/data_type = \"{other}\"");
        }

        Assert.Empty(game.Errors);
        Assert.Equal(warns ? 1 : 0, game.Warnings.Length);
        Assert.All(game.Warnings, x => Assert.Contains("res://ItemView.tscn", x));
    }

    [Fact]
    public void SeparateProject_RegistersItsScenesWithTheGame()
    {
        var models = new GodotConsumer("Billing.Models", "namespace Billing.Models { public class Invoice { } }", "Billing/Models");
        var billing = new GodotConsumer("Billing", "", "Billing", references: models).WithScene("Invoice.tscn", "metadata/data_type = \"Invoice\"");
        var game = new GodotConsumer("Game", "", references: [models, billing]);

        Assert.Equal("res://Billing/Invoice.tscn", game.FindScene("Billing.Models.Invoice"));
    }

    [Fact]
    public void SeparateProject_WithSameRootNamespace_RegistersItsScenes()
    {
        var levels = new GodotConsumer("Game", "namespace Game { public class Level { } }", "Levels", "Levels")
            .WithScene("LevelView.tscn", "metadata/data_type = \"Level\"");
        var game = new GodotConsumer("Game", "namespace Game { public class Menu { } }", references: levels)
            .WithScene("MenuView.tscn", "metadata/data_type = \"Menu\"");

        Assert.Equal("res://Levels/LevelView.tscn", game.FindScene("Game.Level"));
        Assert.Equal("res://MenuView.tscn", game.FindScene("Game.Menu"));
    }

    [Theory]
    [InlineData("Views/Settings/AboutView.tscn", "GeneratedScenes.Views.Settings.AboutView")]
    [InlineData("2d-map.tscn", "GeneratedScenes._2d_map")]
    [InlineData("class.tscn", "GeneratedScenes.@class")]
    public void Scene_GeneratesMemberAfterItsPath(string scene, string member)
    {
        var game = new GodotConsumer("Game", $$"""
            namespace Game
            {
                public class Model { }
                public static class Probe { public static object Scene => {{member}}; }
            }
            """).WithScene(scene, "metadata/data_type = \"Model\"");

        Assert.Empty(game.Errors);
    }

    [Fact]
    public void SeparateProject_NamesScenesFromItsOwnFolder()
    {
        var billing = new GodotConsumer("Billing", "namespace Billing.Models { public class Invoice { } }", "Billing")
            .WithScene("Views/InvoiceView.tscn", "metadata/data_type = \"Billing.Models.Invoice\"");
        var game = new GodotConsumer("Game", "namespace Game { public static class Probe { public static object Scene => Billing.GeneratedScenes.Views.InvoiceView; } }",
            references: billing);

        Assert.Empty(game.Errors);
    }

    [Theory]
    [InlineData("Views.tscn", "Views/EditView.tscn", "A folder and a scene generate 'GeneratedScenes.Views'")]
    [InlineData("my-view.tscn", "my_view.tscn", "Two scenes generate 'GeneratedScenes.my_view'")]
    [InlineData("Views/Views.tscn", null, "'Views' has the name of the class that contains it")]
    [InlineData("GeneratedScenes.tscn", null, "'GeneratedScenes' has the name of the class that contains it")]
    public void Scene_ClashingMemberName_ReportsError(string first, string? second, string error)
    {
        var game = new GodotConsumer("Game", "namespace Game { public class Model { } }").WithScene(first, "metadata/data_type = \"Model\"");
        if (second != null)
        {
            game.WithScene(second, "metadata/data_type = \"Model\"");
        }

        Assert.Contains(error, Assert.Single(game.Errors));
    }

    [Theory]
    [InlineData("Edit", null)]
    [InlineData("Other", "cannot convert from 'Game.Other'")]
    public void Bind_GeneratedScene_CompilesOnlyForItsModel(string model, string? error)
    {
        var game = new GodotConsumer("Game", $$"""
            namespace Game
            {
                public class Bindable : System.ComponentModel.INotifyPropertyChanged { public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged; }
                public class Edit : Bindable { }
                public class Other : Bindable { }
                public static class Setup
                {
                    public static void Run() => GeneratedScenes.EditView.Bind(null!, new {{model}}());
                }
            }
            """).WithScene("EditView.tscn", "metadata/data_type = \"Edit\"");

        if (error != null)
        {
            Assert.Contains(error, Assert.Single(game.Errors));
        }
        else
        {
            Assert.Empty(game.Errors);
        }
    }
}
